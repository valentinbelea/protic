using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Data.Configurations.Classes;
using DocumentPortal.Models.Classes;
using DocumentPortal.Services.Shifts;
using DocumentPortal.Services.Subjects;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Classes;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Classes
{
    // ---- Lookups of the pages and dialogs ----

    public sealed record LookupCycle(int Id, string Name, string Color, bool UsesSpecializations);
    public sealed record LookupLevel(int Id, int CycleId, string Name, string ShortName, byte GradeNumber, bool IsActive, int? DefaultShiftId);
    public sealed record LookupTrack(int Id, string Name, bool IsActive, IReadOnlyList<int> CycleIds);
    public sealed record LookupProfile(int Id, int TrackId, string Name, bool IsActive);
    public sealed record LookupSpecialization(int Id, int ProfileId, int TrackId, string Name, string? ShortName, bool IsActive)
    {
        public string Short => string.IsNullOrWhiteSpace(ShortName) ? Name : ShortName!;
    }
    public sealed record LookupRegime(int Id, string Name, RegimeKind Kind, bool IsActive);
    public sealed record LookupSubject(int Id, string Name, bool IsActive);
    public sealed record LookupRoom(int Id, string Code, string Name, int? BuildingId, string? Building, short? Floor,
        string RoomType, string RoomTypeColor, short Capacity, bool IsActive);
    public sealed record LookupTeacher(int Id, string Name, bool Eligible, IReadOnlyList<string> FormTeacherOf);
    public sealed record LookupBuilding(int Id, string Name);

    public sealed class ClassLookups
    {
        public IReadOnlyList<LookupCycle> Cycles { get; init; } = Array.Empty<LookupCycle>();
        public IReadOnlyList<LookupLevel> Levels { get; init; } = Array.Empty<LookupLevel>();
        public IReadOnlyList<LookupTrack> Tracks { get; init; } = Array.Empty<LookupTrack>();
        public IReadOnlyList<LookupProfile> Profiles { get; init; } = Array.Empty<LookupProfile>();
        public IReadOnlyList<LookupSpecialization> Specializations { get; init; } = Array.Empty<LookupSpecialization>();
        public IReadOnlyList<LookupRegime> Regimes { get; init; } = Array.Empty<LookupRegime>();
        public IReadOnlyList<LookupSubject> Subjects { get; init; } = Array.Empty<LookupSubject>();
        public IReadOnlyList<ShiftCard> Shifts { get; init; } = Array.Empty<ShiftCard>();
        public IReadOnlyList<LookupRoom> Rooms { get; init; } = Array.Empty<LookupRoom>();
        public IReadOnlyList<LookupTeacher> Teachers { get; init; } = Array.Empty<LookupTeacher>();
        public IReadOnlyList<LookupBuilding> Buildings { get; init; } = Array.Empty<LookupBuilding>();

        public LookupLevel? Level(int? id) => Levels.FirstOrDefault(l => l.Id == id);
        public LookupCycle? Cycle(int? id) => Cycles.FirstOrDefault(c => c.Id == id);
        public ShiftCard? Shift(int? id) => Shifts.FirstOrDefault(s => s.Id == id);
        public LookupSpecialization? Specialization(int? id) => Specializations.FirstOrDefault(s => s.Id == id);
        public LookupRoom? Room(int? id) => Rooms.FirstOrDefault(r => r.Id == id);
        public LookupRegime? Regime(int? id) => Regimes.FirstOrDefault(r => r.Id == id);
    }

    // ---- List ----

    /// <summary>Incomplete configuration of a class (labels are localization keys).</summary>
    public static class ClassProblems
    {
        public const string NoRegime = "no study regime";
        public const string NoSpecialization = "no specialization";
        public const string NoIntensiveSubject = "no intensive subject";
        public const string NoLanguage = "no teaching language";
        public const string NoStudents = "no students";
        public const string NoRoom = "no home room";
        public const string NoTeacher = "no form teacher";
        public const string RoomTooSmall = "home room too small";
        public const string InactiveShift = "inactive shift";
        public const string InactiveRoom = "inactive home room";
        public const string GroupNumbers = "groups do not add up";
    }

    public sealed record ClassItem(
        int Id, string DisplayName, string Suffix,
        int LevelId, string LevelName, string LevelShortName, byte GradeNumber, int LevelOrder,
        int CycleId, string CycleName, string CycleColor, int CycleOrder,
        int? TrackId, string? TrackName, int? ProfileId, string? ProfileName,
        int? SpecializationId, string? SpecializationName, string? SpecializationShort,
        int? RegimeId, string? RegimeName, RegimeKind RegimeKind, string? IntensiveSubject, string? TeachingLanguage,
        int StudentCount,
        int ShiftId, string ShiftCode, string ShiftName, string ShiftColor, bool ShiftActive, string? ShiftRange, bool IsShiftInherited,
        int? HomeRoomId, string? RoomCode, short? RoomCapacity, int? BuildingId, string? BuildingName, short? Floor,
        int? FormTeacherId, string? FormTeacherName,
        int GroupSetCount, string Color, bool IsActive, string? Notes, int? PreviousYearClassId,
        IReadOnlyList<string> Problems, string RowVersion)
    {
        public bool IsIncomplete => Problems.Count > 0;
    }

    public sealed record ShiftShare(int ShiftId, string Name, string Color, int Classes, int Students);

    public sealed record ClassSummary(int Active, int Students, IReadOnlyList<ShiftShare> PerShift, int WithoutRoom, int WithoutTeacher, int Incomplete)
    {
        public decimal Average => Active == 0 ? 0 : Math.Round((decimal)Students / Active, 1);
    }

    public sealed record ClassListResult(IReadOnlyList<ClassItem> Items, ClassSummary Summary, int Total);

    /// <summary>Result of a save: the sets whose numbers no longer match, and the other classes of the form teacher.</summary>
    public sealed record ClassSaveOutcome(int Id, IReadOnlyList<GroupSetProblem> AffectedSets, IReadOnlyList<string> FormTeacherElsewhere);

    // ---- Generation ----

    public sealed record GenerationLevel(LookupLevel Level, LookupCycle Cycle, IReadOnlyList<string> Existing, int ExistingStudents);

    public sealed record GenerationRow(GenerateRowInput Input, string DisplayName, LookupLevel Level, IReadOnlyList<ServiceMessage> Errors);

    public sealed record GenerationPreview(IReadOnlyList<GenerationRow> Rows, int Existing, int ExistingStudents)
    {
        public bool HasErrors => Rows.Any(r => r.Errors.Count > 0);
    }

    public interface IStudentClassService
    {
        ClassPermissions Permissions { get; }
        Task<ShiftYear?> GetYearAsync(int? yearId);
        Task<ClassLookups> GetLookupsAsync(int yearId, int? exceptClassId = null);
        Task<ServiceResult<ClassListResult>> ListAsync(int yearId, ClassFilter filter);
        Task<ServiceResult<StudentClass>> GetAsync(int id);
        Task<ServiceResult<ClassSaveOutcome>> CreateAsync(int yearId, ClassInput input);
        Task<ServiceResult<ClassSaveOutcome>> UpdateAsync(int id, ClassInput input, byte[]? rowVersion);
        Task<ServiceResult> SetActiveAsync(int id, bool isActive);
        Task<ServiceResult> DeleteAsync(int id);
        /// <summary>The first free suffix of a level (for the add dialog).</summary>
        Task<string> SuggestSuffixAsync(int yearId, int levelId);

        /// <summary>Active levels with their existing classes (grid of "Generate classes").</summary>
        Task<ServiceResult<IReadOnlyList<GenerationLevel>>> GetGenerationLevelsAsync(int yearId);
        /// <summary>The classes to add so that the selected levels reach the desired totals (nothing is saved).</summary>
        Task<ServiceResult<GenerationPreview>> PreviewGenerationAsync(int yearId, IReadOnlyList<GenerateLevelInput> levels);
        /// <summary>Checks the edited preview again and adds the selected classes in one transaction.</summary>
        Task<ServiceResult<GenerationPreview>> CheckGenerationAsync(int yearId, IReadOnlyList<GenerateRowInput> rows);
        Task<ServiceResult<int>> GenerateAsync(int yearId, IReadOnlyList<GenerateRowInput> rows);
    }

    public class StudentClassService : IStudentClassService
    {
        public const string ClosedYear = "The school year {0} is closed: its classes are read only.";
        public const string DuplicateClass = "The class {0} already exists in the school year.";
        public const int MaxClassesPerLevel = 60;

        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;
        private readonly IShiftService _shifts;
        private readonly IStudentGroupConflictService _conflicts;

        public StudentClassService(ApplicationDbContext db, ITenantContext tenant, IShiftService shifts, IStudentGroupConflictService conflicts)
        {
            _db = db;
            _tenant = tenant;
            _shifts = shifts;
            _conflicts = conflicts;
        }

        public ClassPermissions Permissions => ClassPermissions.For(_tenant);
        private int InstitutionId => _tenant.InstitutionId!.Value;

        public Task<ShiftYear?> GetYearAsync(int? yearId) => _shifts.GetYearAsync(yearId);

        internal static ServiceResult Closed(ShiftYear year) => ServiceResult.Fail(ServiceErrorKind.Conflict, new ServiceMessage(ClosedYear, year.Name));

        /// <summary>The year exists and is open (writes).</summary>
        internal static async Task<(ShiftYear? Year, ServiceResult? Error)> OpenYearAsync(IShiftService shifts, int yearId)
        {
            var year = await shifts.GetYearAsync(yearId);
            if (year == null) return (null, ServiceResult.NotFound());
            return year.IsClosed ? (year, Closed(year)) : (year, null);
        }

        // ---- Lookups ----

        public async Task<ClassLookups> GetLookupsAsync(int yearId, int? exceptClassId = null)
        {
            var rules = await ClassRules.LoadAsync(_db, yearId);
            var cycles = await _db.EducationCycles.AsNoTracking().OrderBy(c => c.DisplayOrder).ThenBy(c => c.GradeFrom)
                .Select(c => new { c.Id, c.Name, c.Color, c.IsActive }).ToListAsync();
            var levels = await _db.GradeLevels.AsNoTracking()
                .OrderBy(l => l.EducationCycle!.DisplayOrder).ThenBy(l => l.GradeNumber).ThenBy(l => l.DisplayOrder)
                .Select(l => new { l.Id, l.EducationCycleId, l.DisplayName, l.ShortName, l.GradeNumber, Active = l.IsActive && l.EducationCycle!.IsActive })
                .ToListAsync();
            var tracks = await _db.EducationTracks.AsNoTracking().OrderBy(t => t.DisplayOrder).ThenBy(t => t.Name)
                .Select(t => new LookupTrack(t.Id, t.Name, t.IsActive, t.Cycles.Select(c => c.EducationCycleId).ToList())).ToListAsync();
            var profiles = await _db.Profiles.AsNoTracking().OrderBy(p => p.DisplayOrder).ThenBy(p => p.Name)
                .Select(p => new LookupProfile(p.Id, p.EducationTrackId, p.Name, p.IsActive)).ToListAsync();
            var specs = await _db.Specializations.AsNoTracking().OrderBy(s => s.DisplayOrder).ThenBy(s => s.Name)
                .Select(s => new LookupSpecialization(s.Id, s.ProfileId, s.Profile!.EducationTrackId, s.Name, s.ShortName, s.IsActive)).ToListAsync();
            var regimes = await _db.StudyRegimes.AsNoTracking().OrderBy(r => r.DisplayOrder).ThenBy(r => r.Name)
                .Select(r => new { r.Id, r.Code, r.Name, r.IsActive }).ToListAsync();
            var subjects = await _db.Subjects.AsNoTracking().OrderBy(s => s.DisplayOrder).ThenBy(s => s.Name)
                .Select(s => new LookupSubject(s.Id, s.Name, s.IsActive)).ToListAsync();
            var shifts = (await _shifts.ListAsync(yearId)).Value ?? Array.Empty<ShiftCard>();
            var rooms = await _db.Rooms.AsNoTracking()
                .OrderBy(r => r.Building == null ? "" : r.Building.Name).ThenBy(r => r.Floor).ThenBy(r => r.Code)
                .Select(r => new LookupRoom(r.Id, r.Code, r.Name, r.BuildingId, r.Building == null ? null : r.Building.Name, r.Floor,
                    r.RoomType!.Name, r.RoomType.Color, r.Capacity, r.IsActive && (r.Building == null || r.Building.IsActive)))
                .ToListAsync();
            var formTeachers = await _db.StudentClasses.AsNoTracking()
                .Where(c => c.SchoolYearId == yearId && c.FormTeacherInstitutionId != null && c.Id != exceptClassId)
                .Select(c => new { Teacher = c.FormTeacherInstitutionId!.Value, c.DisplayName }).ToListAsync();
            var teachers = await _db.TeacherInstitutions.AsNoTracking().OrderBy(t => t.DisplayName)
                .Select(t => new { t.Id, t.DisplayName, t.IsActive }).ToListAsync();
            var buildings = await _db.Buildings.AsNoTracking().OrderBy(b => b.Name).Select(b => new LookupBuilding(b.Id, b.Name)).ToListAsync();

            return new ClassLookups
            {
                Cycles = cycles.Select(c => new LookupCycle(c.Id, c.Name, c.Color, rules.CycleUsesSpecializations(c.Id))).ToList(),
                Levels = levels.Select(l => new LookupLevel(l.Id, l.EducationCycleId, l.DisplayName, l.ShortName, l.GradeNumber, l.Active, rules.DefaultShift(l.Id))).ToList(),
                Tracks = tracks,
                Profiles = profiles,
                Specializations = specs,
                Regimes = regimes.Select(r => new LookupRegime(r.Id, r.Name, StudyRegimes.Kind(r.Code, r.Name), r.IsActive)).ToList(),
                Subjects = subjects,
                Shifts = shifts,
                Rooms = rooms,
                Teachers = teachers.Select(t => new LookupTeacher(t.Id, t.DisplayName, rules.EligibleTeachers.Contains(t.Id),
                    formTeachers.Where(f => f.Teacher == t.Id).Select(f => f.DisplayName).OrderBy(n => n).ToList())).ToList(),
                Buildings = buildings
            };
        }

        // ---- List ----

        public async Task<ServiceResult<ClassListResult>> ListAsync(int yearId, ClassFilter filter)
        {
            if (!Permissions.CanView) return ServiceResult<ClassListResult>.Forbidden();
            var all = await LoadItemsAsync(yearId);
            var active = all.Where(c => c.IsActive).ToList();
            var summary = new ClassSummary(active.Count, active.Sum(c => c.StudentCount),
                active.GroupBy(c => new { c.ShiftId, c.ShiftName, c.ShiftColor })
                    .Select(g => new ShiftShare(g.Key.ShiftId, g.Key.ShiftName, g.Key.ShiftColor, g.Count(), g.Sum(c => c.StudentCount)))
                    .OrderBy(s => s.Name).ToList(),
                active.Count(c => c.HomeRoomId == null), active.Count(c => c.FormTeacherId == null), active.Count(c => c.IsIncomplete));

            IEnumerable<ClassItem> q = all;
            var status = filter.Status ?? "active";
            if (status == "active") q = q.Where(c => c.IsActive);
            else if (status == "inactive") q = q.Where(c => !c.IsActive);
            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var s = filter.Search.Trim();
                q = q.Where(c => c.DisplayName.Contains(s, StringComparison.OrdinalIgnoreCase)
                                 || c.DisplayName.Replace(" ", "").Contains(s.Replace(" ", ""), StringComparison.OrdinalIgnoreCase));
            }
            if (filter.CycleId != null) q = q.Where(c => c.CycleId == filter.CycleId);
            if (filter.LevelId != null) q = q.Where(c => c.LevelId == filter.LevelId);
            if (filter.TrackId != null) q = q.Where(c => c.TrackId == filter.TrackId);
            if (filter.ProfileId != null) q = q.Where(c => c.ProfileId == filter.ProfileId);
            if (filter.SpecializationId != null) q = q.Where(c => c.SpecializationId == filter.SpecializationId);
            if (filter.RegimeId != null) q = q.Where(c => c.RegimeId == filter.RegimeId);
            if (filter.ShiftId != null) q = q.Where(c => c.ShiftId == filter.ShiftId);
            if (filter.BuildingId != null) q = q.Where(c => c.BuildingId == filter.BuildingId);
            if (filter.WithoutRoom) q = q.Where(c => c.HomeRoomId == null);
            if (filter.WithoutTeacher) q = q.Where(c => c.FormTeacherId == null);
            if (filter.Incomplete) q = q.Where(c => c.IsIncomplete);
            var items = Sort(q, filter).ToList();
            return ServiceResult<ClassListResult>.Ok(new ClassListResult(items, summary, all.Count));
        }

        private static IEnumerable<ClassItem> Natural(IEnumerable<ClassItem> q) =>
            q.OrderBy(c => c.CycleOrder).ThenBy(c => c.GradeNumber).ThenBy(c => c.LevelOrder).ThenBy(c => ClassSuffixes.SortKey(c.Suffix));

        private static IEnumerable<ClassItem> Sort(IEnumerable<ClassItem> q, ClassFilter f)
        {
            var natural = Natural(q).ToList();
            IOrderedEnumerable<ClassItem>? sorted = f.Sort switch
            {
                "students" => f.Desc ? natural.OrderByDescending(c => c.StudentCount) : natural.OrderBy(c => c.StudentCount),
                "specialization" => f.Desc ? natural.OrderByDescending(c => c.SpecializationShort) : natural.OrderBy(c => c.SpecializationShort),
                "regime" => f.Desc ? natural.OrderByDescending(c => c.RegimeName) : natural.OrderBy(c => c.RegimeName),
                "shift" => f.Desc ? natural.OrderByDescending(c => c.ShiftName) : natural.OrderBy(c => c.ShiftName),
                "room" => f.Desc ? natural.OrderByDescending(c => c.RoomCode) : natural.OrderBy(c => c.RoomCode),
                "teacher" => f.Desc ? natural.OrderByDescending(c => c.FormTeacherName) : natural.OrderBy(c => c.FormTeacherName),
                "groups" => f.Desc ? natural.OrderByDescending(c => c.GroupSetCount) : natural.OrderBy(c => c.GroupSetCount),
                _ => null
            };
            if (sorted != null) return sorted;
            return f.Desc && f.Sort == "name" ? Enumerable.Reverse(natural) : natural;
        }

        /// <summary>Every class of the year with its labels and configuration problems.</summary>
        internal async Task<List<ClassItem>> LoadItemsAsync(int yearId, int? classId = null)
        {
            var rows = await _db.StudentClasses.AsNoTracking().Where(c => c.SchoolYearId == yearId && (classId == null || c.Id == classId))
                .Select(c => new
                {
                    c.Id, c.DisplayName, c.Suffix, c.GradeLevelId, LevelName = c.GradeLevel!.DisplayName, LevelShort = c.GradeLevel.ShortName,
                    c.GradeLevel.GradeNumber, LevelOrder = c.GradeLevel.DisplayOrder,
                    CycleId = c.GradeLevel.EducationCycleId, CycleName = c.GradeLevel.EducationCycle!.Name, CycleColor = c.GradeLevel.EducationCycle.Color,
                    CycleOrder = c.GradeLevel.EducationCycle.DisplayOrder,
                    c.SpecializationId, SpecName = c.Specialization == null ? null : c.Specialization.Name,
                    SpecShort = c.Specialization == null ? null : c.Specialization.ShortName,
                    ProfileId = c.Specialization == null ? (int?)null : c.Specialization.ProfileId,
                    ProfileName = c.Specialization == null ? null : c.Specialization.Profile!.Name,
                    TrackId = c.Specialization == null ? (int?)null : c.Specialization.Profile!.EducationTrackId,
                    TrackName = c.Specialization == null ? null : c.Specialization.Profile!.EducationTrack!.Name,
                    c.StudyRegimeId, RegimeCode = c.StudyRegime == null ? null : c.StudyRegime.Code, RegimeName = c.StudyRegime == null ? null : c.StudyRegime.Name,
                    Intensive = c.IntensiveSubject == null ? null : c.IntensiveSubject.Name, c.TeachingLanguage,
                    c.StudentCount, c.ShiftId, ShiftCode = c.Shift!.Code, ShiftName = c.Shift.Name, ShiftColor = c.Shift.Color, ShiftActive = c.Shift.IsActive,
                    c.IsShiftInherited,
                    c.HomeRoomId, RoomCode = c.HomeRoom == null ? null : c.HomeRoom.Code, RoomCapacity = c.HomeRoom == null ? (short?)null : c.HomeRoom.Capacity,
                    RoomActive = c.HomeRoom == null || c.HomeRoom.IsActive,
                    BuildingId = c.HomeRoom == null ? null : c.HomeRoom.BuildingId,
                    BuildingName = c.HomeRoom == null || c.HomeRoom.Building == null ? null : c.HomeRoom.Building.Name,
                    Floor = c.HomeRoom == null ? null : c.HomeRoom.Floor,
                    c.FormTeacherInstitutionId, Teacher = c.FormTeacher == null ? null : c.FormTeacher.DisplayName,
                    Sets = c.GroupSets.Where(s => s.IsActive).Select(s => new { s.Id, s.Name, s.CoversWholeClass, Counts = s.Groups.Where(g => g.IsActive).Select(g => (int)g.StudentCount).ToList() }).ToList(),
                    c.Color, c.IsActive, c.Notes, c.PreviousYearClassId, c.RowVersion
                }).AsSplitQuery().ToListAsync();

            var rules = await ClassRules.LoadAsync(_db, yearId);
            var shiftRanges = await _db.TimeSlots.AsNoTracking()
                .Where(t => t.Shift!.SchoolYearId == yearId && t.DayOfWeek == null && t.IsActive)
                .GroupBy(t => t.ShiftId).Select(g => new { g.Key, Start = g.Min(t => t.StartTime), End = g.Max(t => t.EndTime) })
                .ToDictionaryAsync(x => x.Key, x => $"{x.Start:HH\\:mm}–{x.End:HH\\:mm}");

            return rows.Select(c =>
            {
                var kind = StudyRegimes.Kind(c.RegimeCode, c.RegimeName);
                var problems = new List<string>();
                if (c.StudyRegimeId == null) problems.Add(ClassProblems.NoRegime);
                if (c.SpecializationId == null && rules.CycleUsesSpecializations(c.CycleId)) problems.Add(ClassProblems.NoSpecialization);
                if (kind == RegimeKind.Intensive && c.Intensive == null) problems.Add(ClassProblems.NoIntensiveSubject);
                if (kind == RegimeKind.Bilingual && c.TeachingLanguage == null) problems.Add(ClassProblems.NoLanguage);
                if (c.StudentCount == 0) problems.Add(ClassProblems.NoStudents);
                if (!c.ShiftActive) problems.Add(ClassProblems.InactiveShift);
                if (c.HomeRoomId == null) problems.Add(ClassProblems.NoRoom);
                else if (!c.RoomActive) problems.Add(ClassProblems.InactiveRoom);
                else if (c.RoomCapacity < c.StudentCount) problems.Add(ClassProblems.RoomTooSmall);
                if (c.FormTeacherInstitutionId == null) problems.Add(ClassProblems.NoTeacher);
                if (c.Sets.Any(s => StudentGroupConflictService.Check(s.Id, s.Name, s.CoversWholeClass, s.Counts, c.StudentCount) != null))
                    problems.Add(ClassProblems.GroupNumbers);
                return new ClassItem(c.Id, c.DisplayName, c.Suffix, c.GradeLevelId, c.LevelName, c.LevelShort, c.GradeNumber, c.LevelOrder,
                    c.CycleId, c.CycleName, c.CycleColor, c.CycleOrder, c.TrackId, c.TrackName, c.ProfileId, c.ProfileName,
                    c.SpecializationId, c.SpecName, string.IsNullOrWhiteSpace(c.SpecShort) ? c.SpecName : c.SpecShort,
                    c.StudyRegimeId, c.RegimeName, kind, c.Intensive, c.TeachingLanguage, c.StudentCount,
                    c.ShiftId, c.ShiftCode, c.ShiftName, c.ShiftColor, c.ShiftActive, shiftRanges.GetValueOrDefault(c.ShiftId), c.IsShiftInherited,
                    c.HomeRoomId, c.RoomCode, c.RoomCapacity, c.BuildingId, c.BuildingName, c.Floor,
                    c.FormTeacherInstitutionId, c.Teacher, c.Sets.Count, c.Color, c.IsActive, c.Notes, c.PreviousYearClassId,
                    problems, Convert.ToBase64String(c.RowVersion));
            }).ToList();
        }

        public async Task<ServiceResult<StudentClass>> GetAsync(int id)
        {
            if (!Permissions.CanView) return ServiceResult<StudentClass>.Forbidden();
            var cls = await _db.StudentClasses.AsNoTracking().Include(c => c.GradeLevel).Include(c => c.Specialization).ThenInclude(s => s!.Profile)
                .FirstOrDefaultAsync(c => c.Id == id);
            return cls == null ? ServiceResult<StudentClass>.NotFound() : ServiceResult<StudentClass>.Ok(cls);
        }

        public async Task<string> SuggestSuffixAsync(int yearId, int levelId)
        {
            var existing = await _db.StudentClasses.AsNoTracking().Where(c => c.SchoolYearId == yearId && c.GradeLevelId == levelId)
                .Select(c => c.Suffix).ToListAsync();
            return ClassSuffixes.Missing(existing, existing.Count + 1).FirstOrDefault() ?? "A";
        }

        // ---- Add / edit ----

        /// <summary>The candidate of the dialog: the intensive subject and the language are kept only for their regime.</summary>
        private static ClassCandidate Candidate(ClassInput input, ClassRules rules, int shiftId)
        {
            var kind = rules.KindOf(input.StudyRegimeId);
            return new ClassCandidate(input.GradeLevelId!.Value, input.Suffix, input.StudentCount ?? 0, input.SpecializationId, input.StudyRegimeId,
                kind == RegimeKind.Intensive ? input.IntensiveSubjectId : null, kind == RegimeKind.Bilingual ? input.TeachingLanguage : null,
                shiftId, input.HomeRoomId, input.FormTeacherInstitutionId);
        }

        private static ServiceResult<T> FirstError<T>(IReadOnlyList<ClassRuleError> errors) =>
            ServiceResult<T>.Fail(ServiceErrorKind.Validation, errors[0].Message, errors[0].Field == null ? null : "Input." + errors[0].Field,
                errors.Skip(1).Select(e => e.Message).ToList());

        /// <summary>Shift of the dialog: null = the default shift of the level (inherited).</summary>
        private static (int? ShiftId, bool Inherited, ClassRuleError? Error) ResolveShift(ClassRules rules, int levelId, int? shiftId)
        {
            if (shiftId != null) return (shiftId, false, null);
            var def = rules.DefaultShift(levelId);
            if (def != null) return (def, true, null);
            var name = rules.Levels.TryGetValue(levelId, out var l) ? l.ShortName : "?";
            return (null, false, new ClassRuleError("ShiftId", new ServiceMessage(ClassRules.NoDefaultShift, name)));
        }

        public async Task<ServiceResult<ClassSaveOutcome>> CreateAsync(int yearId, ClassInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<ClassSaveOutcome>.Forbidden();
            input.Normalize();
            var (_, closed) = await OpenYearAsync(_shifts, yearId);
            if (closed != null) return ServiceResult<ClassSaveOutcome>.From(closed);

            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var rules = await ClassRules.LoadAsync(_db, yearId);
                var (shiftId, inherited, shiftError) = ResolveShift(rules, input.GradeLevelId!.Value, input.ShiftId);
                if (shiftError != null) return FirstError<ClassSaveOutcome>(new[] { shiftError });
                var candidate = Candidate(input, rules, shiftId!.Value);
                var errors = rules.Check(candidate);
                if (errors.Count > 0) return FirstError<ClassSaveOutcome>(errors);
                if (await _db.StudentClasses.AnyAsync(c => c.SchoolYearId == yearId && c.GradeLevelId == candidate.GradeLevelId && c.Suffix == candidate.Suffix))
                    return ServiceResult<ClassSaveOutcome>.Fail(ServiceErrorKind.Validation,
                        new ServiceMessage(DuplicateClass, rules.DisplayName(candidate.GradeLevelId, candidate.Suffix)), "Input.Suffix");
                var cls = new StudentClass
                {
                    InstitutionId = InstitutionId, SchoolYearId = yearId, CreatedAt = DateTime.UtcNow, CreatedByUserId = _tenant.UserId
                };
                Apply(cls, candidate, inherited, rules, input);
                _db.StudentClasses.Add(cls);
                await _db.SaveChangesAsync();
                return ServiceResult<ClassSaveOutcome>.Ok(new ClassSaveOutcome(cls.Id, Array.Empty<GroupSetProblem>(),
                    await FormTeacherElsewhereAsync(yearId, cls.FormTeacherInstitutionId, cls.Id)));
            }, InstitutionTx.Conflict<ClassSaveOutcome>);
        }

        private static void Apply(StudentClass cls, ClassCandidate c, bool inherited, ClassRules rules, ClassInput input)
        {
            cls.GradeLevelId = c.GradeLevelId;
            cls.Suffix = c.Suffix;
            cls.DisplayName = rules.DisplayName(c.GradeLevelId, c.Suffix);
            cls.StudentCount = (short)c.StudentCount;
            cls.SpecializationId = c.SpecializationId;
            cls.StudyRegimeId = c.StudyRegimeId;
            cls.IntensiveSubjectId = c.IntensiveSubjectId;
            cls.TeachingLanguage = c.TeachingLanguage;
            cls.ShiftId = c.ShiftId;
            cls.IsShiftInherited = inherited;
            cls.HomeRoomId = c.HomeRoomId;
            cls.FormTeacherInstitutionId = c.FormTeacherInstitutionId;
            cls.Color = input.Color;
            cls.IsActive = input.IsActive;
            cls.Notes = input.Notes;
        }

        private async Task<IReadOnlyList<string>> FormTeacherElsewhereAsync(int yearId, int? teacherId, int classId)
        {
            if (teacherId == null) return Array.Empty<string>();
            return await _db.StudentClasses.AsNoTracking()
                .Where(c => c.SchoolYearId == yearId && c.FormTeacherInstitutionId == teacherId && c.Id != classId)
                .OrderBy(c => c.DisplayName).Select(c => c.DisplayName).ToListAsync();
        }

        private async Task<(StudentClass? Class, ServiceResult? Error)> LoadForWriteAsync(int id, byte[]? rowVersion)
        {
            var cls = await _db.StudentClasses.FirstOrDefaultAsync(c => c.Id == id);
            if (cls == null) return (null, ServiceResult.NotFound());
            var (_, closed) = await OpenYearAsync(_shifts, cls.SchoolYearId);
            if (closed != null) return (null, closed);
            if (rowVersion != null && !rowVersion.SequenceEqual(cls.RowVersion)) return (null, InstitutionTx.Conflict());
            return (cls, null);
        }

        public async Task<ServiceResult<ClassSaveOutcome>> UpdateAsync(int id, ClassInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManage) return ServiceResult<ClassSaveOutcome>.Forbidden();
            input.Normalize();
            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var (cls, error) = await LoadForWriteAsync(id, rowVersion);
                if (error != null) return ServiceResult<ClassSaveOutcome>.From(error);
                var rules = await ClassRules.LoadAsync(_db, cls!.SchoolYearId);
                var (shiftId, inherited, shiftError) = ResolveShift(rules, input.GradeLevelId!.Value, input.ShiftId);
                if (shiftError != null) return FirstError<ClassSaveOutcome>(new[] { shiftError });
                var candidate = Candidate(input, rules, shiftId!.Value);
                var errors = rules.Check(candidate, cls);
                if (errors.Count > 0) return FirstError<ClassSaveOutcome>(errors);
                if (await _db.StudentClasses.AnyAsync(c => c.Id != id && c.SchoolYearId == cls.SchoolYearId && c.GradeLevelId == candidate.GradeLevelId && c.Suffix == candidate.Suffix))
                    return ServiceResult<ClassSaveOutcome>.Fail(ServiceErrorKind.Validation,
                        new ServiceMessage(DuplicateClass, rules.DisplayName(candidate.GradeLevelId, candidate.Suffix)), "Input.Suffix");
                var countChanged = cls.StudentCount != candidate.StudentCount;
                Apply(cls, candidate, inherited, rules, input);
                cls.UpdatedAt = DateTime.UtcNow;
                cls.UpdatedByUserId = _tenant.UserId;
                await _db.SaveChangesAsync();
                // The sets are not changed: the ones that no longer match are reported, rebalancing is offered.
                var affected = countChanged ? await _conflicts.CheckSetsAsync(id) : Array.Empty<GroupSetProblem>();
                return ServiceResult<ClassSaveOutcome>.Ok(new ClassSaveOutcome(id, affected,
                    await FormTeacherElsewhereAsync(cls.SchoolYearId, cls.FormTeacherInstitutionId, id)));
            }, InstitutionTx.Conflict<ClassSaveOutcome>);
        }

        public async Task<ServiceResult> SetActiveAsync(int id, bool isActive)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var (cls, error) = await LoadForWriteAsync(id, null);
                if (error != null) return error;
                cls!.IsActive = isActive;
                cls.UpdatedAt = DateTime.UtcNow;
                cls.UpdatedByUserId = _tenant.UserId;
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            var (cls, error) = await LoadForWriteAsync(id, null);
            if (error != null) return error;
            if (await _db.StudentClasses.AnyAsync(c => c.PreviousYearClassId == id))
                return ServiceResult.Fail(ServiceErrorKind.Conflict,
                    "The class was promoted to the next school year: delete the class of the next year first, or deactivate this one.");
            _db.StudentClasses.Remove(cls!);
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                _db.ChangeTracker.Clear();
                return ServiceResult.Fail(ServiceErrorKind.Conflict, "The class is used by other data and cannot be deleted. Deactivate it instead.");
            }
            return ServiceResult.Ok();
        }

        // ---- Generation ----

        public async Task<ServiceResult<IReadOnlyList<GenerationLevel>>> GetGenerationLevelsAsync(int yearId)
        {
            if (!Permissions.CanManage) return ServiceResult<IReadOnlyList<GenerationLevel>>.Forbidden();
            var lookups = await GetLookupsAsync(yearId);
            var existing = await _db.StudentClasses.AsNoTracking().Where(c => c.SchoolYearId == yearId)
                .Select(c => new { c.GradeLevelId, c.Suffix, c.StudentCount }).ToListAsync();
            var result = lookups.Levels.Where(l => l.IsActive).Select(l =>
            {
                var mine = existing.Where(e => e.GradeLevelId == l.Id).ToList();
                return new GenerationLevel(l, lookups.Cycle(l.CycleId)!,
                    mine.Select(e => e.Suffix).OrderBy(ClassSuffixes.SortKey).ToList(), mine.Sum(e => e.StudentCount));
            }).ToList();
            return ServiceResult<IReadOnlyList<GenerationLevel>>.Ok(result);
        }

        public async Task<ServiceResult<GenerationPreview>> PreviewGenerationAsync(int yearId, IReadOnlyList<GenerateLevelInput> levels)
        {
            if (!Permissions.CanManage) return ServiceResult<GenerationPreview>.Forbidden();
            var (_, closed) = await OpenYearAsync(_shifts, yearId);
            if (closed != null) return ServiceResult<GenerationPreview>.From(closed);
            var rules = await ClassRules.LoadAsync(_db, yearId);
            var existing = await _db.StudentClasses.AsNoTracking().Where(c => c.SchoolYearId == yearId)
                .Select(c => new { c.GradeLevelId, c.Suffix, c.StudentCount }).ToListAsync();

            var selected = levels.Where(l => l.Selected).ToList();
            if (selected.Count == 0)
                return ServiceResult<GenerationPreview>.Fail(ServiceErrorKind.Validation, "Select at least one level.");
            var errors = new List<ServiceMessage>();
            var rows = new List<GenerateRowInput>();
            foreach (var l in selected)
            {
                if (!rules.Levels.TryGetValue(l.GradeLevelId, out var level) || !level.IsActive) continue;
                var mine = existing.Where(e => e.GradeLevelId == l.GradeLevelId).Select(e => e.Suffix).ToList();
                if (l.DesiredTotal is null or < 0 or > MaxClassesPerLevel)
                {
                    errors.Add(new ServiceMessage("Level {0}: the desired number of classes must be between 0 and {1}.", level.ShortName, MaxClassesPerLevel));
                    continue;
                }
                if (l.StudentCount is < 0 or > ClassLimits.MaxStudents)
                {
                    errors.Add(new ServiceMessage("Level {0}: the number of students per class must be between 0 and {1}.", level.ShortName, ClassLimits.MaxStudents));
                    continue;
                }
                var shiftId = l.ShiftId ?? level.DefaultShiftId;
                if (shiftId == null)
                {
                    errors.Add(new ServiceMessage(ClassRules.NoDefaultShift, level.ShortName));
                    continue;
                }
                foreach (var suffix in ClassSuffixes.Missing(mine, l.DesiredTotal.Value))
                    rows.Add(new GenerateRowInput
                    {
                        GradeLevelId = level.Id, Suffix = suffix, StudentCount = l.StudentCount ?? 0, SpecializationId = l.SpecializationId,
                        StudyRegimeId = l.StudyRegimeId, ShiftId = shiftId, ShiftInherited = shiftId == level.DefaultShiftId
                    });
            }
            if (errors.Count > 0)
                return ServiceResult<GenerationPreview>.Fail(ServiceErrorKind.Validation, errors[0], null, errors.Skip(1).ToList());
            if (rows.Count == 0)
                return ServiceResult<GenerationPreview>.Fail(ServiceErrorKind.Validation,
                    "The selected levels already have the desired number of classes: nothing to add.");
            return ServiceResult<GenerationPreview>.Ok(await BuildPreviewAsync(yearId, rows, rules));
        }

        public async Task<ServiceResult<GenerationPreview>> CheckGenerationAsync(int yearId, IReadOnlyList<GenerateRowInput> rows)
        {
            if (!Permissions.CanManage) return ServiceResult<GenerationPreview>.Forbidden();
            var rules = await ClassRules.LoadAsync(_db, yearId);
            return ServiceResult<GenerationPreview>.Ok(await BuildPreviewAsync(yearId, rows, rules));
        }

        /// <summary>Checks every row: the rules of a class, duplicates in the database and inside the preview.</summary>
        private async Task<GenerationPreview> BuildPreviewAsync(int yearId, IReadOnlyList<GenerateRowInput> rows, ClassRules rules)
        {
            var existing = await _db.StudentClasses.AsNoTracking().Where(c => c.SchoolYearId == yearId)
                .Select(c => new { c.GradeLevelId, c.Suffix, c.StudentCount }).ToListAsync();
            var taken = existing.Select(e => (e.GradeLevelId, e.Suffix)).ToHashSet();
            var levelsOfRows = rows.Select(r => r.GradeLevelId).ToHashSet();
            var seen = new HashSet<(int, string)>();
            var result = new List<GenerationRow>();
            foreach (var r in rows)
            {
                r.Suffix = ClassSuffixes.Normalize(r.Suffix);
                if (!rules.Levels.TryGetValue(r.GradeLevelId, out var level)) continue;
                var lookupLevel = new LookupLevel(level.Id, level.CycleId, level.ShortName, level.ShortName, level.GradeNumber, level.IsActive, level.DefaultShiftId);
                var errors = new List<ServiceMessage>();
                if (r.Selected)
                {
                    if (r.StudentCount is null or < 0 or > ClassLimits.MaxStudents)
                        errors.Add(new ServiceMessage("The number of students must be between {0} and {1}.", 0, ClassLimits.MaxStudents));
                    if (r.ShiftId == null) errors.Add(new ServiceMessage(ClassRules.NoDefaultShift, level.ShortName));
                    else
                        errors.AddRange(rules.Check(new ClassCandidate(r.GradeLevelId, r.Suffix, r.StudentCount ?? 0, r.SpecializationId, r.StudyRegimeId,
                            null, null, r.ShiftId.Value, r.HomeRoomId, r.FormTeacherInstitutionId)).Select(e => e.Message));
                    var key = (r.GradeLevelId, r.Suffix);
                    if (taken.Contains(key) || !seen.Add(key))
                        errors.Add(new ServiceMessage(DuplicateClass, rules.DisplayName(r.GradeLevelId, r.Suffix)));
                }
                result.Add(new GenerationRow(r, rules.DisplayName(r.GradeLevelId, r.Suffix), lookupLevel, errors));
            }
            var existingOfLevels = existing.Where(e => levelsOfRows.Contains(e.GradeLevelId)).ToList();
            return new GenerationPreview(result, existingOfLevels.Count, existingOfLevels.Sum(e => e.StudentCount));
        }

        public async Task<ServiceResult<int>> GenerateAsync(int yearId, IReadOnlyList<GenerateRowInput> rows)
        {
            if (!Permissions.CanManage) return ServiceResult<int>.Forbidden();
            var (_, closed) = await OpenYearAsync(_shifts, yearId);
            if (closed != null) return ServiceResult<int>.From(closed);
            if (!rows.Any(r => r.Selected))
                return ServiceResult<int>.Fail(ServiceErrorKind.Validation, "Select at least one class to add.");

            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var rules = await ClassRules.LoadAsync(_db, yearId);
                var preview = await BuildPreviewAsync(yearId, rows, rules);
                var errors = preview.Rows.Where(r => r.Input.Selected).SelectMany(r => r.Errors.Select(e => new ServiceMessage("{0}: {1}", r.DisplayName, e))).ToList();
                if (errors.Count > 0)
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation,
                        new ServiceMessage("The classes were not added: {0} problem(s). Correct the preview and try again.", errors.Count), null, errors);
                var now = DateTime.UtcNow;
                var count = 0;
                foreach (var r in preview.Rows.Where(r => r.Input.Selected).Select(r => r.Input))
                {
                    var level = rules.Levels[r.GradeLevelId];
                    _db.StudentClasses.Add(new StudentClass
                    {
                        InstitutionId = InstitutionId, SchoolYearId = yearId, GradeLevelId = r.GradeLevelId, Suffix = r.Suffix,
                        DisplayName = rules.DisplayName(r.GradeLevelId, r.Suffix), StudentCount = (short)(r.StudentCount ?? 0),
                        SpecializationId = r.SpecializationId, StudyRegimeId = r.StudyRegimeId, ShiftId = r.ShiftId!.Value,
                        IsShiftInherited = r.ShiftId == level.DefaultShiftId, HomeRoomId = r.HomeRoomId,
                        FormTeacherInstitutionId = r.FormTeacherInstitutionId, Color = "#DCE8FB", IsActive = true,
                        CreatedAt = now, CreatedByUserId = _tenant.UserId
                    });
                    count++;
                }
                await _db.SaveChangesAsync();
                return ServiceResult<int>.Ok(count);
            }, InstitutionTx.Conflict<int>);
        }
    }
}
