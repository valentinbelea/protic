using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.Classes;
using DocumentPortal.Services.Shifts;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Classes;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Classes
{
    public sealed record PromotionYear(int Id, string Name);

    /// <summary>One class of the previous year and what it becomes in the target year.</summary>
    public sealed record PromotionRow(
        int SourceClassId, string SourceName, int StudentCount, string? Specialization, string? Regime, string? FormTeacher, string? HomeRoom,
        int GroupSetCount, int? TargetLevelId, string? TargetLevelName, string Suffix, int? ShiftId, bool ShiftInherited,
        string? AlreadyPromotedAs, bool Selected, IReadOnlyList<ServiceMessage> Errors, IReadOnlyList<ServiceMessage> Notes)
    {
        public bool IsTerminal => TargetLevelId == null;
        public bool CanPromote => !IsTerminal && AlreadyPromotedAs == null;
        public string? TargetName => TargetLevelName == null ? null : $"{TargetLevelName} {Suffix}";
    }

    public sealed record PromotionPreview(IReadOnlyList<PromotionYear> SourceYears, int? SourceYearId, IReadOnlyList<PromotionRow> Rows)
    {
        public int ToCreate => Rows.Count(r => r.Selected && r.CanPromote);
        public bool HasErrors => Rows.Any(r => r.Selected && r.CanPromote && r.Errors.Count > 0);
    }

    public interface IClassPromotionService
    {
        ClassPermissions Permissions { get; }
        /// <summary>The classes of the source year (default: the previous school year) promoted to the next level of their cycle.</summary>
        Task<ServiceResult<PromotionPreview>> PreviewAsync(int targetYearId, PromotionInput input);
        /// <summary>Adds the selected classes in one transaction; the source classes are not changed.</summary>
        Task<ServiceResult<int>> PromoteAsync(int targetYearId, PromotionInput input);
    }

    public class ClassPromotionService : IClassPromotionService
    {
        public const string AlreadyPromoted = "already promoted as {0}";
        public const string TeacherNotCopied = "The form teacher {0} has no active configuration in the target year: not copied.";
        public const string RoomNotCopied = "The home room {0} is inactive or too small: not copied.";
        public const string SpecNotCopied = "The specialization {0} is not available for the target level: not copied.";

        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;
        private readonly IShiftService _shifts;

        public ClassPromotionService(ApplicationDbContext db, ITenantContext tenant, IShiftService shifts)
        {
            _db = db;
            _tenant = tenant;
            _shifts = shifts;
        }

        public ClassPermissions Permissions => ClassPermissions.For(_tenant);
        private int InstitutionId => _tenant.InstitutionId!.Value;

        private sealed record Plan(PromotionRow Row, StudentClass Source, ClassCandidate? Candidate);

        public async Task<ServiceResult<PromotionPreview>> PreviewAsync(int targetYearId, PromotionInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<PromotionPreview>.Forbidden();
            var (_, closed) = await StudentClassService.OpenYearAsync(_shifts, targetYearId);
            if (closed != null) return ServiceResult<PromotionPreview>.From(closed);
            var (preview, _) = await BuildAsync(targetYearId, input);
            return ServiceResult<PromotionPreview>.Ok(preview);
        }

        private async Task<(PromotionPreview Preview, List<Plan> Plans)> BuildAsync(int targetYearId, PromotionInput input)
        {
            var target = await _db.SchoolYears.AsNoTracking().FirstAsync(y => y.Id == targetYearId);
            var sourceYears = await _db.SchoolYears.AsNoTracking().Where(y => y.StartDate < target.StartDate)
                .OrderByDescending(y => y.StartDate).Select(y => new PromotionYear(y.Id, y.Name)).ToListAsync();
            var sourceYearId = input.SourceYearId != null && sourceYears.Any(y => y.Id == input.SourceYearId) ? input.SourceYearId : sourceYears.FirstOrDefault()?.Id;
            if (sourceYearId == null) return (new PromotionPreview(sourceYears, null, Array.Empty<PromotionRow>()), new List<Plan>());

            var rules = await ClassRules.LoadAsync(_db, targetYearId);
            var sources = await _db.StudentClasses.AsNoTracking().Where(c => c.SchoolYearId == sourceYearId && c.IsActive)
                .Include(c => c.GradeLevel).Include(c => c.Specialization).Include(c => c.StudyRegime).Include(c => c.FormTeacher).Include(c => c.HomeRoom)
                .Include(c => c.GroupSets).ThenInclude(s => s.Groups).Include(c => c.GroupSets).ThenInclude(s => s.Subjects)
                .AsSplitQuery().ToListAsync();
            var targetClasses = await _db.StudentClasses.AsNoTracking().Where(c => c.SchoolYearId == targetYearId)
                .Select(c => new { c.GradeLevelId, c.Suffix, c.DisplayName, c.PreviousYearClassId }).ToListAsync();
            var promoted = targetClasses.Where(c => c.PreviousYearClassId != null).ToDictionary(c => c.PreviousYearClassId!.Value, c => c.DisplayName);
            var taken = targetClasses.Select(c => (c.GradeLevelId, c.Suffix)).ToHashSet();
            var rowInputs = input.Rows.ToDictionary(r => r.SourceClassId);
            var opts = input.Options;
            var seen = new HashSet<(int, string)>();
            var plans = new List<Plan>();

            foreach (var src in sources.OrderBy(c => c.GradeLevel!.GradeNumber).ThenBy(c => ClassSuffixes.SortKey(c.Suffix)))
            {
                var next = rules.Levels.Values.Where(l => l.CycleId == src.GradeLevel!.EducationCycleId && l.GradeNumber == src.GradeLevel.GradeNumber + 1 && l.IsActive)
                    .OrderBy(l => l.DisplayOrder).FirstOrDefault();
                rowInputs.TryGetValue(src.Id, out var ri);
                var suffix = ClassSuffixes.Normalize(string.IsNullOrWhiteSpace(ri?.Suffix) ? src.Suffix : ri!.Suffix);
                var already = promoted.GetValueOrDefault(src.Id);
                var errors = new List<ServiceMessage>();
                var notes = new List<ServiceMessage>();
                int? shiftId = null;
                var inherited = false;
                // First preview: a class that already exists in the target year starts deselected (it is not copied).
                var selectedNow = ri?.Selected ?? !(next != null && taken.Contains((next.Id, suffix)));
                ClassCandidate? candidate = null;

                if (next != null && already == null)
                {
                    shiftId = ri?.ShiftId ?? next.DefaultShiftId;
                    inherited = ri?.ShiftId == null && next.DefaultShiftId != null;
                    var specId = opts.CopySpecialization ? src.SpecializationId : null;
                    if (specId != null && (!rules.Specs.TryGetValue(specId.Value, out var spec) || !spec.IsActive || !rules.TrackCycles.Contains((spec.TrackId, next.CycleId))))
                    {
                        notes.Add(new ServiceMessage(SpecNotCopied, src.Specialization?.Name ?? "?"));
                        specId = null;
                    }
                    var regimeId = opts.CopyRegime && src.StudyRegimeId != null && rules.Regimes.TryGetValue(src.StudyRegimeId.Value, out var reg) && reg.IsActive ? src.StudyRegimeId : null;
                    var kind = rules.KindOf(regimeId);
                    var count = opts.CopyStudentCount ? src.StudentCount : 0;
                    var teacherId = opts.CopyFormTeacher ? src.FormTeacherInstitutionId : null;
                    if (teacherId != null && !rules.EligibleTeachers.Contains(teacherId.Value))
                    {
                        notes.Add(new ServiceMessage(TeacherNotCopied, src.FormTeacher?.DisplayName ?? "?"));
                        teacherId = null;
                    }
                    var roomId = opts.CopyHomeRoom ? src.HomeRoomId : null;
                    if (roomId != null && (!rules.Rooms.TryGetValue(roomId.Value, out var room) || !room.IsActive || room.Capacity < count))
                    {
                        notes.Add(new ServiceMessage(RoomNotCopied, src.HomeRoom?.Code ?? "?"));
                        roomId = null;
                    }
                    if (shiftId == null) errors.Add(new ServiceMessage(ClassRules.NoDefaultShift, next.ShortName));
                    else
                    {
                        candidate = new ClassCandidate(next.Id, suffix, count, specId, regimeId,
                            kind == RegimeKind.Intensive ? src.IntensiveSubjectId : null, kind == RegimeKind.Bilingual ? src.TeachingLanguage : null,
                            shiftId.Value, roomId, teacherId);
                        errors.AddRange(rules.Check(candidate).Select(e => e.Message));
                    }
                    if (selectedNow && (taken.Contains((next.Id, suffix)) || !seen.Add((next.Id, suffix))))
                        errors.Add(new ServiceMessage(StudentClassService.DuplicateClass, rules.DisplayName(next.Id, suffix)));
                    else if (!selectedNow && taken.Contains((next.Id, suffix)))
                        notes.Add(new ServiceMessage(StudentClassService.DuplicateClass, rules.DisplayName(next.Id, suffix)));
                }

                var row = new PromotionRow(src.Id, src.DisplayName, src.StudentCount, src.Specialization?.ShortName ?? src.Specialization?.Name,
                    src.StudyRegime?.Name, src.FormTeacher?.DisplayName, src.HomeRoom?.Code, src.GroupSets.Count,
                    next?.Id, next?.ShortName, suffix, shiftId, inherited, already,
                    next != null && already == null && selectedNow, errors, notes);
                plans.Add(new Plan(row, src, candidate));
            }
            return (new PromotionPreview(sourceYears, sourceYearId, plans.Select(p => p.Row).ToList()), plans);
        }

        public async Task<ServiceResult<int>> PromoteAsync(int targetYearId, PromotionInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<int>.Forbidden();
            var (_, closed) = await StudentClassService.OpenYearAsync(_shifts, targetYearId);
            if (closed != null) return ServiceResult<int>.From(closed);

            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var (preview, plans) = await BuildAsync(targetYearId, input);
                var chosen = plans.Where(p => p.Row.Selected && p.Row.CanPromote).ToList();
                if (chosen.Count == 0)
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, "Select at least one class to promote.");
                var errors = chosen.SelectMany(p => p.Row.Errors.Select(e => new ServiceMessage("{0}: {1}", p.Row.SourceName, e))).ToList();
                if (errors.Count > 0)
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation,
                        new ServiceMessage("The classes were not added: {0} problem(s). Correct the preview and try again.", errors.Count), null, errors);
                var rules = await ClassRules.LoadAsync(_db, targetYearId);
                var now = DateTime.UtcNow;
                foreach (var p in chosen)
                {
                    var c = p.Candidate!;
                    var cls = new StudentClass
                    {
                        InstitutionId = InstitutionId, SchoolYearId = targetYearId, GradeLevelId = c.GradeLevelId, Suffix = c.Suffix,
                        DisplayName = rules.DisplayName(c.GradeLevelId, c.Suffix), StudentCount = (short)c.StudentCount,
                        SpecializationId = c.SpecializationId, StudyRegimeId = c.StudyRegimeId, IntensiveSubjectId = c.IntensiveSubjectId,
                        TeachingLanguage = c.TeachingLanguage, ShiftId = c.ShiftId, IsShiftInherited = p.Row.ShiftInherited,
                        HomeRoomId = c.HomeRoomId, FormTeacherInstitutionId = c.FormTeacherInstitutionId, PreviousYearClassId = p.Source.Id,
                        Color = p.Source.Color, IsActive = true, Notes = p.Source.Notes, CreatedAt = now, CreatedByUserId = _tenant.UserId
                    };
                    if (input.Options.CopyGroups)
                        foreach (var s in p.Source.GroupSets)
                        {
                            var set = new StudentGroupSet
                            {
                                InstitutionId = InstitutionId, Name = s.Name, Description = s.Description, CoversWholeClass = s.CoversWholeClass,
                                IsActive = s.IsActive, CreatedAt = now, CreatedByUserId = _tenant.UserId
                            };
                            foreach (var g in s.Groups)
                                set.Groups.Add(new StudentGroup
                                {
                                    InstitutionId = InstitutionId, Code = g.Code, Name = g.Name, StudentCount = g.StudentCount, SubjectId = g.SubjectId,
                                    Color = g.Color, DisplayOrder = g.DisplayOrder, IsActive = g.IsActive, CreatedAt = now, CreatedByUserId = _tenant.UserId
                                });
                            foreach (var x in s.Subjects)
                                set.Subjects.Add(new StudentGroupSetSubject
                                {
                                    InstitutionId = InstitutionId, SubjectId = x.SubjectId, ActivityTypeId = x.ActivityTypeId, CreatedAt = now, CreatedByUserId = _tenant.UserId
                                });
                            cls.GroupSets.Add(set);
                        }
                    _db.StudentClasses.Add(cls);
                }
                await _db.SaveChangesAsync();
                return ServiceResult<int>.Ok(chosen.Count);
            }, InstitutionTx.Conflict<int>);
        }
    }
}
