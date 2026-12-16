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
    public sealed record GroupView(int Id, int SetId, string Code, string Name, int StudentCount, int? SubjectId, string? SubjectName,
        string Color, int DisplayOrder, bool IsActive, string RowVersion);

    public sealed record SetSubjectView(int SubjectId, string SubjectName, int? ActivityTypeId, string? ActivityName)
    {
        public string Key => ActivityTypeId == null ? SubjectId.ToString() : $"{SubjectId}:{ActivityTypeId}";
    }

    public sealed record GroupSetView(int Id, int ClassId, string Name, string? Description, bool CoversWholeClass, bool IsActive,
        IReadOnlyList<GroupView> Groups, IReadOnlyList<SetSubjectView> Subjects, GroupSetProblem? Problem, string RowVersion)
    {
        public int ActiveTotal => Groups.Where(g => g.IsActive).Sum(g => g.StudentCount);
    }

    public sealed record ClassGroupsView(int ClassId, int YearId, string ClassName, int StudentCount, bool IsActive, IReadOnlyList<GroupSetView> Sets);

    /// <summary>An activity of a subject a set can be linked to (SubjectActivityTypes).</summary>
    public sealed record SubjectActivityOption(int SubjectId, string SubjectName, int ActivityTypeId, string ActivityName);

    public sealed record GroupGenerationPreview(int ClassStudents, int? EffectiveCapacity, string? RoomCode, bool ReplacesExisting,
        IReadOnlyList<GeneratedGroupRow> Rows);

    public interface IStudentGroupService
    {
        ClassPermissions Permissions { get; }
        Task<ServiceResult<ClassGroupsView>> GetClassAsync(int classId);
        Task<IReadOnlyList<SubjectActivityOption>> GetSubjectActivitiesAsync();
        Task<ServiceResult<GroupSetView>> GetSetAsync(int setId);
        Task<ServiceResult<GroupView>> GetGroupAsync(int groupId);

        Task<ServiceResult<int>> CreateSetAsync(int classId, GroupSetInput input);
        Task<ServiceResult> UpdateSetAsync(int setId, GroupSetInput input, byte[]? rowVersion);
        Task<ServiceResult> DeleteSetAsync(int setId);

        Task<ServiceResult<int>> CreateGroupAsync(int setId, GroupInput input);
        Task<ServiceResult> UpdateGroupAsync(int groupId, GroupInput input, byte[]? rowVersion);
        Task<ServiceResult> DeleteGroupAsync(int groupId);

        /// <summary>Saves the counts of the groups of a set together (drag of the separators, numeric editing).</summary>
        Task<ServiceResult> SaveCountsAsync(GroupCountsInput input);
        /// <summary>Brings the active groups of the set to the number of students of the class (explicit action).</summary>
        Task<ServiceResult> RebalanceAsync(int setId);

        Task<ServiceResult<GroupGenerationPreview>> PreviewGenerationAsync(int classId, GenerateGroupsInput input);
        Task<ServiceResult<int>> GenerateAsync(int classId, GenerateGroupsInput input);
    }

    public class StudentGroupService : IStudentGroupService
    {
        public const string DuplicateSet = "The class already has a set named {0}.";
        public const string ExistingSet = "The class already has a set named {0}. Confirm to replace it (its groups are deleted).";
        public const string DuplicateCode = "The set already has a group with the code {0}.";
        public const string TooMany = "The groups of the set would have {0} students, more than the {1} of the class.";
        public const string MustEqual = "The groups of a set that covers the whole class must add up to {1} students (now {0}).";

        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;
        private readonly IShiftService _shifts;
        private readonly IRoomCompatibilityService _rooms;

        public StudentGroupService(ApplicationDbContext db, ITenantContext tenant, IShiftService shifts, IRoomCompatibilityService rooms)
        {
            _db = db;
            _tenant = tenant;
            _shifts = shifts;
            _rooms = rooms;
        }

        public ClassPermissions Permissions => ClassPermissions.For(_tenant);
        private int InstitutionId => _tenant.InstitutionId!.Value;

        // ---- Reading ----

        public async Task<ServiceResult<ClassGroupsView>> GetClassAsync(int classId)
        {
            if (!Permissions.CanView) return ServiceResult<ClassGroupsView>.Forbidden();
            var cls = await _db.StudentClasses.AsNoTracking().Where(c => c.Id == classId)
                .Select(c => new { c.Id, c.SchoolYearId, c.DisplayName, c.StudentCount, c.IsActive }).FirstOrDefaultAsync();
            if (cls == null) return ServiceResult<ClassGroupsView>.NotFound();
            var sets = await LoadSetsAsync(s => s.StudentClassId == classId, cls.StudentCount);
            return ServiceResult<ClassGroupsView>.Ok(new ClassGroupsView(cls.Id, cls.SchoolYearId, cls.DisplayName, cls.StudentCount, cls.IsActive, sets));
        }

        private async Task<List<GroupSetView>> LoadSetsAsync(System.Linq.Expressions.Expression<Func<StudentGroupSet, bool>> where, int classStudents)
        {
            var sets = await _db.StudentGroupSets.AsNoTracking().Where(where)
                .Include(s => s.Groups).ThenInclude(g => g.Subject)
                .Include(s => s.Subjects).ThenInclude(x => x.Subject)
                .Include(s => s.Subjects).ThenInclude(x => x.ActivityType)
                .AsSplitQuery().ToListAsync();
            return sets.OrderBy(s => s.Name).Select(s => ToView(s, classStudents)).ToList();
        }

        internal static GroupSetView ToView(StudentGroupSet s, int classStudents) => new(
            s.Id, s.StudentClassId, s.Name, s.Description, s.CoversWholeClass, s.IsActive,
            s.Groups.OrderBy(g => g.DisplayOrder).ThenBy(g => g.Code)
                .Select(g => new GroupView(g.Id, g.StudentGroupSetId, g.Code, g.Name, g.StudentCount, g.SubjectId, g.Subject?.Name, g.Color, g.DisplayOrder, g.IsActive,
                    Convert.ToBase64String(g.RowVersion))).ToList(),
            s.Subjects.OrderBy(x => x.Subject?.Name).ThenBy(x => x.ActivityType?.Name)
                .Select(x => new SetSubjectView(x.SubjectId, x.Subject?.Name ?? "?", x.ActivityTypeId, x.ActivityType?.Name)).ToList(),
            s.IsActive ? StudentGroupConflictService.Check(s.Id, s.Name, s.CoversWholeClass, s.Groups.Where(g => g.IsActive).Select(g => (int)g.StudentCount), classStudents) : null,
            Convert.ToBase64String(s.RowVersion));

        public async Task<IReadOnlyList<SubjectActivityOption>> GetSubjectActivitiesAsync() =>
            await _db.SubjectActivityTypes.AsNoTracking().Where(x => x.Subject!.IsActive)
                .OrderBy(x => x.Subject!.DisplayOrder).ThenBy(x => x.Subject!.Name).ThenBy(x => x.ActivityType!.DisplayOrder)
                .Select(x => new SubjectActivityOption(x.SubjectId, x.Subject!.Name, x.ActivityTypeId, x.ActivityType!.Name)).ToListAsync();

        public async Task<ServiceResult<GroupSetView>> GetSetAsync(int setId)
        {
            if (!Permissions.CanView) return ServiceResult<GroupSetView>.Forbidden();
            var count = await _db.StudentGroupSets.AsNoTracking().Where(s => s.Id == setId).Select(s => (int?)s.StudentClass!.StudentCount).FirstOrDefaultAsync();
            if (count == null) return ServiceResult<GroupSetView>.NotFound();
            return ServiceResult<GroupSetView>.Ok((await LoadSetsAsync(s => s.Id == setId, count.Value)).Single());
        }

        public async Task<ServiceResult<GroupView>> GetGroupAsync(int groupId)
        {
            if (!Permissions.CanView) return ServiceResult<GroupView>.Forbidden();
            var g = await _db.StudentGroups.AsNoTracking().Include(x => x.Subject).FirstOrDefaultAsync(x => x.Id == groupId);
            return g == null ? ServiceResult<GroupView>.NotFound()
                : ServiceResult<GroupView>.Ok(new GroupView(g.Id, g.StudentGroupSetId, g.Code, g.Name, g.StudentCount, g.SubjectId, g.Subject?.Name, g.Color, g.DisplayOrder, g.IsActive, Convert.ToBase64String(g.RowVersion)));
        }

        // ---- Common checks ----

        /// <summary>The class (tracked) of a write, with the open-year check.</summary>
        private async Task<(StudentClass? Class, ServiceResult? Error)> ClassForWriteAsync(int classId)
        {
            var cls = await _db.StudentClasses.FirstOrDefaultAsync(c => c.Id == classId);
            if (cls == null) return (null, ServiceResult.NotFound());
            var (_, closed) = await StudentClassService.OpenYearAsync(_shifts, cls.SchoolYearId);
            return closed != null ? (null, closed) : (cls, null);
        }

        private async Task<(StudentGroupSet? Set, StudentClass? Class, ServiceResult? Error)> SetForWriteAsync(int setId, byte[]? rowVersion)
        {
            var set = await _db.StudentGroupSets.Include(s => s.Groups).Include(s => s.Subjects).AsSplitQuery().FirstOrDefaultAsync(s => s.Id == setId);
            if (set == null) return (null, null, ServiceResult.NotFound());
            var (cls, error) = await ClassForWriteAsync(set.StudentClassId);
            if (error != null) return (null, null, error);
            if (rowVersion != null && !rowVersion.SequenceEqual(set.RowVersion)) return (null, null, InstitutionTx.Conflict());
            return (set, cls, null);
        }

        /// <summary>Links "subject" or "subject:activity" → (subject, activity?), checked against the subjects of the institution.</summary>
        private async Task<(List<(int SubjectId, int? ActivityTypeId)> Links, ServiceResult? Error)> ParseSubjectsAsync(IEnumerable<string> keys)
        {
            var links = new List<(int, int?)>();
            foreach (var key in keys.Where(k => !string.IsNullOrWhiteSpace(k)).Distinct())
            {
                var parts = key.Split(':');
                if (!int.TryParse(parts[0], out var subjectId)) continue;
                int? activity = parts.Length > 1 && int.TryParse(parts[1], out var a) ? a : null;
                links.Add((subjectId, activity));
            }
            var subjectIds = links.Select(l => l.Item1).Distinct().ToList();
            var known = await _db.Subjects.Where(s => subjectIds.Contains(s.Id)).Select(s => s.Id).ToListAsync();
            var pairs = await _db.SubjectActivityTypes.Where(x => subjectIds.Contains(x.SubjectId)).Select(x => new { x.SubjectId, x.ActivityTypeId }).ToListAsync();
            foreach (var (s, a) in links)
                if (!known.Contains(s) || a != null && !pairs.Any(p => p.SubjectId == s && p.ActivityTypeId == a))
                    return (links, ServiceResult.Fail(ServiceErrorKind.Validation, "A selected subject or activity does not exist.", "Input.Subjects"));
            return (links, null);
        }

        private void SetSubjects(StudentGroupSet set, List<(int SubjectId, int? ActivityTypeId)> links)
        {
            // A link to the whole subject covers its activities: the specific links of the same subject are redundant.
            var normalized = links.Where(l => l.ActivityTypeId == null || !links.Contains((l.SubjectId, null))).Distinct().ToList();
            foreach (var old in set.Subjects.Where(x => !normalized.Contains((x.SubjectId, x.ActivityTypeId))).ToList())
                _db.StudentGroupSetSubjects.Remove(old);
            foreach (var (s, a) in normalized.Where(l => !set.Subjects.Any(x => x.SubjectId == l.SubjectId && x.ActivityTypeId == l.ActivityTypeId)))
                set.Subjects.Add(new StudentGroupSetSubject
                {
                    InstitutionId = InstitutionId, SubjectId = s, ActivityTypeId = a, CreatedAt = DateTime.UtcNow, CreatedByUserId = _tenant.UserId
                });
        }

        private void Touch(StudentGroupSet set)
        {
            set.UpdatedAt = DateTime.UtcNow;
            set.UpdatedByUserId = _tenant.UserId;
        }

        // ---- Sets ----

        public async Task<ServiceResult<int>> CreateSetAsync(int classId, GroupSetInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<int>.Forbidden();
            input.Normalize();
            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var (cls, error) = await ClassForWriteAsync(classId);
                if (error != null) return ServiceResult<int>.From(error);
                if (await _db.StudentGroupSets.AnyAsync(s => s.StudentClassId == classId && s.Name == input.Name))
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, new ServiceMessage(DuplicateSet, input.Name), "Input.Name");
                var (links, invalid) = await ParseSubjectsAsync(input.Subjects);
                if (invalid != null) return ServiceResult<int>.From(invalid);
                var set = new StudentGroupSet
                {
                    InstitutionId = InstitutionId, StudentClassId = cls!.Id, Name = input.Name, Description = input.Description,
                    CoversWholeClass = input.CoversWholeClass, IsActive = input.IsActive, CreatedAt = DateTime.UtcNow, CreatedByUserId = _tenant.UserId
                };
                SetSubjects(set, links);
                _db.StudentGroupSets.Add(set);
                await _db.SaveChangesAsync();
                return ServiceResult<int>.Ok(set.Id);
            }, InstitutionTx.Conflict<int>);
        }

        public async Task<ServiceResult> UpdateSetAsync(int setId, GroupSetInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            input.Normalize();
            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var (set, cls, error) = await SetForWriteAsync(setId, rowVersion);
                if (error != null) return error;
                if (await _db.StudentGroupSets.AnyAsync(s => s.StudentClassId == set!.StudentClassId && s.Id != setId && s.Name == input.Name))
                    return ServiceResult.Fail(ServiceErrorKind.Validation, new ServiceMessage(DuplicateSet, input.Name), "Input.Name");
                var (links, invalid) = await ParseSubjectsAsync(input.Subjects);
                if (invalid != null) return invalid;
                set!.Name = input.Name;
                set.Description = input.Description;
                set.CoversWholeClass = input.CoversWholeClass;
                set.IsActive = input.IsActive;
                SetSubjects(set, links);
                Touch(set);
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        public async Task<ServiceResult> DeleteSetAsync(int setId)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var (set, _, error) = await SetForWriteAsync(setId, null);
                if (error != null) return error;
                _db.StudentGroupSets.Remove(set!);
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        // ---- Groups ----

        private async Task<ServiceResult?> CheckGroupAsync(GroupInput input)
        {
            if (input.SubjectId != null && !await _db.Subjects.AnyAsync(s => s.Id == input.SubjectId))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The subject does not exist.", "Input.SubjectId");
            return null;
        }

        /// <summary>No set may exceed the class (a complete set is checked when its counts are saved together).</summary>
        private static ServiceResult? CheckTotal(StudentGroupSet set, StudentClass cls)
        {
            var total = set.Groups.Where(g => g.IsActive).Sum(g => g.StudentCount);
            return total > cls.StudentCount
                ? ServiceResult.Fail(ServiceErrorKind.Validation, new ServiceMessage(TooMany, total, cls.StudentCount), "Input.StudentCount")
                : null;
        }

        public async Task<ServiceResult<int>> CreateGroupAsync(int setId, GroupInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<int>.Forbidden();
            input.Normalize();
            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var (set, cls, error) = await SetForWriteAsync(setId, null);
                if (error != null) return ServiceResult<int>.From(error);
                var invalid = await CheckGroupAsync(input);
                if (invalid != null) return ServiceResult<int>.From(invalid);
                if (set!.Groups.Any(g => g.Code == input.Code))
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, new ServiceMessage(DuplicateCode, input.Code), "Input.Code");
                if (set.Groups.Count >= ClassLimits.MaxGroups)
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, new ServiceMessage("A set can have at most {0} groups.", ClassLimits.MaxGroups));
                var group = new StudentGroup
                {
                    InstitutionId = InstitutionId, StudentClassId = set.StudentClassId, Code = input.Code, Name = input.Name,
                    StudentCount = (short)input.StudentCount!.Value, SubjectId = input.SubjectId, Color = input.Color, IsActive = input.IsActive,
                    DisplayOrder = set.Groups.Count == 0 ? 10 : Math.Min(ClassLimits.MaxDisplayOrder, set.Groups.Max(g => g.DisplayOrder) + 10),
                    CreatedAt = DateTime.UtcNow, CreatedByUserId = _tenant.UserId
                };
                set.Groups.Add(group);
                var total = CheckTotal(set, cls!);
                if (total != null) return ServiceResult<int>.From(total);
                Touch(set);
                await _db.SaveChangesAsync();
                return ServiceResult<int>.Ok(group.Id);
            }, InstitutionTx.Conflict<int>);
        }

        public async Task<ServiceResult> UpdateGroupAsync(int groupId, GroupInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            input.Normalize();
            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var setId = await _db.StudentGroups.Where(g => g.Id == groupId).Select(g => (int?)g.StudentGroupSetId).FirstOrDefaultAsync();
                if (setId == null) return ServiceResult.NotFound();
                var (set, cls, error) = await SetForWriteAsync(setId.Value, null);
                if (error != null) return error;
                var group = set!.Groups.Single(g => g.Id == groupId);
                if (rowVersion != null && !rowVersion.SequenceEqual(group.RowVersion)) return InstitutionTx.Conflict();
                var invalid = await CheckGroupAsync(input);
                if (invalid != null) return invalid;
                if (set.Groups.Any(g => g.Id != groupId && g.Code == input.Code))
                    return ServiceResult.Fail(ServiceErrorKind.Validation, new ServiceMessage(DuplicateCode, input.Code), "Input.Code");
                group.Code = input.Code;
                group.Name = input.Name;
                group.StudentCount = (short)input.StudentCount!.Value;
                group.SubjectId = input.SubjectId;
                group.Color = input.Color;
                group.IsActive = input.IsActive;
                group.UpdatedAt = DateTime.UtcNow;
                group.UpdatedByUserId = _tenant.UserId;
                var total = CheckTotal(set, cls!);
                if (total != null) return total;
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        public async Task<ServiceResult> DeleteGroupAsync(int groupId)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var setId = await _db.StudentGroups.Where(g => g.Id == groupId).Select(g => (int?)g.StudentGroupSetId).FirstOrDefaultAsync();
                if (setId == null) return ServiceResult.NotFound();
                var (set, _, error) = await SetForWriteAsync(setId.Value, null);
                if (error != null) return error;
                _db.StudentGroups.Remove(set!.Groups.Single(g => g.Id == groupId));
                Touch(set);
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        public async Task<ServiceResult> SaveCountsAsync(GroupCountsInput input)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            byte[]? rowVersion = null;
            if (!string.IsNullOrEmpty(input.RowVersion))
                try { rowVersion = Convert.FromBase64String(input.RowVersion); } catch (FormatException) { return InstitutionTx.Conflict(); }
            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var (set, cls, error) = await SetForWriteAsync(input.SetId, rowVersion);
                if (error != null) return error;
                foreach (var item in input.Groups)
                {
                    var group = set!.Groups.FirstOrDefault(g => g.Id == item.Id);
                    if (group == null) return InstitutionTx.Conflict();
                    if (item.StudentCount is < 0 or > ClassLimits.MaxStudents)
                        return ServiceResult.Fail(ServiceErrorKind.Validation, new ServiceMessage("The number of students must be between {0} and {1}.", 0, ClassLimits.MaxStudents));
                    if (group.StudentCount != item.StudentCount)
                    {
                        group.StudentCount = (short)item.StudentCount;
                        group.UpdatedAt = DateTime.UtcNow;
                        group.UpdatedByUserId = _tenant.UserId;
                    }
                }
                var total = set!.Groups.Where(g => g.IsActive).Sum(g => g.StudentCount);
                if (total > cls!.StudentCount)
                    return ServiceResult.Fail(ServiceErrorKind.Validation, new ServiceMessage(TooMany, total, cls.StudentCount));
                if (set.CoversWholeClass && set.IsActive && total != cls.StudentCount)
                    return ServiceResult.Fail(ServiceErrorKind.Validation, new ServiceMessage(MustEqual, total, cls.StudentCount));
                Touch(set);
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        public async Task<ServiceResult> RebalanceAsync(int setId)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var (set, cls, error) = await SetForWriteAsync(setId, null);
                if (error != null) return error;
                var active = set!.Groups.Where(g => g.IsActive).OrderBy(g => g.DisplayOrder).ThenBy(g => g.Code).ToList();
                if (active.Count == 0) return ServiceResult.Fail(ServiceErrorKind.Validation, "The set has no active group.");
                var counts = GroupMath.Rebalance(active.Select(g => (int)g.StudentCount).ToList(), cls!.StudentCount);
                for (var i = 0; i < active.Count; i++) active[i].StudentCount = (short)counts[i];
                Touch(set);
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        // ---- Generation of a set ----

        /// <summary>Capacity of a group in a room: equipped seats when the rules of the subject activity require them.</summary>
        private async Task<(int? Capacity, string? RoomCode, ServiceResult? Error)> RoomCapacityAsync(GenerateGroupsInput input)
        {
            if (input.RoomId == null)
                return (null, null, ServiceResult.Fail(ServiceErrorKind.Validation, "Choose the room the groups must fit in.", "Input.RoomId"));
            var room = await _db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == input.RoomId);
            if (room == null) return (null, null, ServiceResult.NotFound());
            if (!room.IsActive) return (null, room.Code, ServiceResult.Fail(ServiceErrorKind.Validation, ClassRules.RoomMissing, "Input.RoomId"));
            var subjectId = input.SubjectIds.FirstOrDefault();
            if (subjectId == 0) return (room.Capacity, room.Code, null);
            var rules = await _rooms.GetRulesAsync(subjectId, input.ActivityTypeId);
            if (rules == null) return (room.Capacity, room.Code, null);
            // Capacity is judged for one student: what matters here is the type of the room and the seats it offers.
            var eval = RoomCompatibility.Evaluate(rules, new RoomCandidate(room.Id, room.RoomTypeId, room.Capacity, room.EquippedSeats, room.IsActive), 1);
            if (eval.Reasons.HasFlag(RoomIneligibility.IncompatibleType))
                return (null, room.Code, ServiceResult.Fail(ServiceErrorKind.Validation,
                    new ServiceMessage("The room {0} is not suitable for the chosen subject and activity.", room.Code), "Input.RoomId"));
            if (eval.Reasons.HasFlag(RoomIneligibility.InsufficientEquippedSeats))
                return (null, room.Code, ServiceResult.Fail(ServiceErrorKind.Validation,
                    new ServiceMessage("The room {0} has no equipped seats recorded, which the subject requires.", room.Code), "Input.RoomId"));
            return (eval.EffectiveCapacity ?? room.Capacity, room.Code, null);
        }

        public async Task<ServiceResult<GroupGenerationPreview>> PreviewGenerationAsync(int classId, GenerateGroupsInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<GroupGenerationPreview>.Forbidden();
            input.Normalize();
            var cls = await _db.StudentClasses.AsNoTracking().Where(c => c.Id == classId).Select(c => new { c.StudentCount }).FirstOrDefaultAsync();
            if (cls == null) return ServiceResult<GroupGenerationPreview>.NotFound();
            if (string.IsNullOrEmpty(input.SetName))
                return ServiceResult<GroupGenerationPreview>.Fail(ServiceErrorKind.Validation, "The set name is required.", "Input.SetName");

            int count;
            int? capacity = null;
            string? roomCode = null;
            switch (input.Mode)
            {
                case "capacity":
                    if (input.MaxPerGroup is null or < 1)
                        return ServiceResult<GroupGenerationPreview>.Fail(ServiceErrorKind.Validation, "Enter the maximum number of students per group.", "Input.MaxPerGroup");
                    capacity = input.MaxPerGroup;
                    count = GroupMath.CountByCapacity(cls.StudentCount, capacity.Value);
                    break;
                case "room":
                    var (cap, code, error) = await RoomCapacityAsync(input);
                    if (error != null) return ServiceResult<GroupGenerationPreview>.From(error);
                    if (cap is null or < 1)
                        return ServiceResult<GroupGenerationPreview>.Fail(ServiceErrorKind.Validation,
                            new ServiceMessage("The room {0} has no usable seats.", code ?? "?"), "Input.RoomId");
                    capacity = cap;
                    roomCode = code;
                    count = GroupMath.CountByCapacity(cls.StudentCount, cap.Value);
                    break;
                default:
                    if (input.GroupCount is null or < 1 or > ClassLimits.MaxGroups)
                        return ServiceResult<GroupGenerationPreview>.Fail(ServiceErrorKind.Validation,
                            new ServiceMessage("The number of groups must be between {0} and {1}.", 1, ClassLimits.MaxGroups), "Input.GroupCount");
                    count = input.GroupCount.Value;
                    break;
            }
            if (count > ClassLimits.MaxGroups)
                return ServiceResult<GroupGenerationPreview>.Fail(ServiceErrorKind.Validation,
                    new ServiceMessage("The number of groups must be between {0} and {1}.", 1, ClassLimits.MaxGroups));
            var counts = input.Balanced ? GroupMath.Split(cls.StudentCount, count) : Enumerable.Repeat(0, count).ToList();
            var prefix = input.Prefix ?? "Grupa";
            // A language set gets one subject per group (German group → Limba germană) when the counts match.
            var perGroupSubject = input.SubjectIds.Count == count && count > 1;
            var rows = counts.Select((c, i) => new GeneratedGroupRow
            {
                Code = "G" + (i + 1), Name = $"{prefix} {i + 1}", StudentCount = c,
                SubjectId = perGroupSubject ? input.SubjectIds[i] : null
            }).ToList();
            var exists = await _db.StudentGroupSets.AnyAsync(s => s.StudentClassId == classId && s.Name == input.SetName);
            return ServiceResult<GroupGenerationPreview>.Ok(new GroupGenerationPreview(cls.StudentCount, capacity, roomCode, exists, rows));
        }

        public async Task<ServiceResult<int>> GenerateAsync(int classId, GenerateGroupsInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<int>.Forbidden();
            input.Normalize();
            if (input.Rows.Count == 0 || input.Rows.Count > ClassLimits.MaxGroups)
                return ServiceResult<int>.Fail(ServiceErrorKind.Validation, new ServiceMessage("The number of groups must be between {0} and {1}.", 1, ClassLimits.MaxGroups));
            foreach (var r in input.Rows)
            {
                r.Code = (r.Code ?? string.Empty).Trim();
                r.Name = (r.Name ?? string.Empty).Trim();
                if (r.Code.Length is 0 or > ClassLimits.GroupCode || r.Name.Length is 0 or > ClassLimits.GroupName)
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, "Every group needs a code (at most 10 characters) and a name (at most 50).");
                if (r.StudentCount is < 0 or > ClassLimits.MaxStudents)
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, new ServiceMessage("The number of students must be between {0} and {1}.", 0, ClassLimits.MaxStudents));
            }
            if (input.Rows.Select(r => r.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count() != input.Rows.Count)
                return ServiceResult<int>.Fail(ServiceErrorKind.Validation, "The codes of the groups must be different.");

            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var (cls, error) = await ClassForWriteAsync(classId);
                if (error != null) return ServiceResult<int>.From(error);
                var total = input.Rows.Sum(r => r.StudentCount);
                if (total > cls!.StudentCount)
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, new ServiceMessage(TooMany, total, cls.StudentCount));
                if (total != cls.StudentCount)
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, new ServiceMessage(MustEqual, total, cls.StudentCount));
                var keys = input.SubjectIds.Select(s => input.ActivityTypeId == null ? s.ToString() : $"{s}:{input.ActivityTypeId}").ToList();
                var (links, invalid) = await ParseSubjectsAsync(keys);
                if (invalid != null) return ServiceResult<int>.From(invalid);
                var groupSubjects = input.Rows.Where(r => r.SubjectId != null).Select(r => r.SubjectId!.Value).Distinct().ToList();
                if (groupSubjects.Count > 0 && await _db.Subjects.CountAsync(s => groupSubjects.Contains(s.Id)) != groupSubjects.Count)
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, "The subject does not exist.");

                var existing = await _db.StudentGroupSets.FirstOrDefaultAsync(s => s.StudentClassId == classId && s.Name == input.SetName);
                if (existing != null)
                {
                    if (!input.ReplaceExisting)
                        return ServiceResult<int>.Fail(ServiceErrorKind.Conflict, new ServiceMessage(ExistingSet, input.SetName));
                    _db.StudentGroupSets.Remove(existing);
                    await _db.SaveChangesAsync();
                }
                var now = DateTime.UtcNow;
                var set = new StudentGroupSet
                {
                    InstitutionId = InstitutionId, StudentClassId = classId, Name = input.SetName, CoversWholeClass = true, IsActive = true,
                    CreatedAt = now, CreatedByUserId = _tenant.UserId
                };
                SetSubjects(set, links);
                for (var i = 0; i < input.Rows.Count; i++)
                {
                    var r = input.Rows[i];
                    set.Groups.Add(new StudentGroup
                    {
                        InstitutionId = InstitutionId, StudentClassId = classId, Code = r.Code, Name = r.Name, StudentCount = (short)r.StudentCount,
                        SubjectId = r.SubjectId, Color = SubjectService.Palette[i % SubjectService.Palette.Count], DisplayOrder = (i + 1) * 10,
                        IsActive = true, CreatedAt = now, CreatedByUserId = _tenant.UserId
                    });
                }
                _db.StudentGroupSets.Add(set);
                await _db.SaveChangesAsync();
                return ServiceResult<int>.Ok(set.Id);
            }, InstitutionTx.Conflict<int>);
        }
    }
}
