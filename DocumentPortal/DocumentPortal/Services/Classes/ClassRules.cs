using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.Classes;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Classes
{
    /// <summary>The values of a class the rules check (dialog, generation, promotion).</summary>
    public sealed record ClassCandidate(
        int GradeLevelId, string Suffix, int StudentCount, int? SpecializationId, int? StudyRegimeId, int? IntensiveSubjectId,
        string? TeachingLanguage, int ShiftId, int? HomeRoomId, int? FormTeacherInstitutionId);

    /// <summary>A rule broken by a class, with the input field it belongs to.</summary>
    public sealed record ClassRuleError(string? Field, ServiceMessage Message);

    /// <summary>
    /// Everything the rules of the classes of a school year need, read once (a generation checks dozens of classes).
    /// A value the class already has is accepted even if it became inactive meanwhile; a new value must be active.
    /// </summary>
    public sealed class ClassRules
    {
        public sealed record Level(int Id, int CycleId, string CycleName, string ShortName, byte GradeNumber, bool IsActive, int DisplayOrder, int? DefaultShiftId);
        public sealed record Spec(int Id, int TrackId, bool IsActive, string Name);
        public sealed record Regime(int Id, string Name, RegimeKind Kind, bool IsActive);
        public sealed record ShiftInfo(int Id, string Name, bool IsActive);
        public sealed record Room(int Id, string Code, short Capacity, bool IsActive);

        public const string LevelMissing = "The level does not exist or is inactive.";
        public const string SuffixInvalid = "The suffix may contain only letters and digits.";
        public const string SpecMissing = "The specialization does not exist or is inactive.";
        public const string SpecOutsideCycle = "The specialization {0} does not belong to a track of the cycle {1}.";
        public const string RegimeMissing = "The study regime does not exist or is inactive.";
        public const string SubjectMissing = "The intensive subject does not exist or is inactive.";
        public const string ShiftMissing = "The shift does not exist in the school year or is inactive.";
        public const string NoDefaultShift = "The level {0} has no default shift: choose a shift.";
        public const string RoomMissing = "The room does not exist or is inactive.";
        public const string RoomTooSmall = "The room {0} has {1} seats, the class has {2} students.";
        public const string TeacherNotEligible = "The form teacher must be an active teacher with an active configuration in the school year.";

        public Dictionary<int, Level> Levels { get; private init; } = new();
        public Dictionary<int, Spec> Specs { get; private init; } = new();
        public HashSet<(int Track, int Cycle)> TrackCycles { get; private init; } = new();
        public Dictionary<int, Regime> Regimes { get; private init; } = new();
        public Dictionary<int, bool> Subjects { get; private init; } = new();
        public Dictionary<int, ShiftInfo> Shifts { get; private init; } = new();
        public Dictionary<int, Room> Rooms { get; private init; } = new();
        public HashSet<int> EligibleTeachers { get; private init; } = new();

        public static async Task<ClassRules> LoadAsync(ApplicationDbContext db, int yearId)
        {
            var defaults = await db.ShiftGradeLevels.AsNoTracking().Where(g => g.SchoolYearId == yearId)
                .ToDictionaryAsync(g => g.GradeLevelId, g => g.ShiftId);
            var levels = await db.GradeLevels.AsNoTracking()
                .Select(l => new { l.Id, l.EducationCycleId, Cycle = l.EducationCycle!.Name, l.ShortName, l.GradeNumber, l.IsActive, l.DisplayOrder, CycleActive = l.EducationCycle.IsActive })
                .ToListAsync();
            var specs = await db.Specializations.AsNoTracking()
                .Select(s => new Spec(s.Id, s.Profile!.EducationTrackId, s.IsActive && s.Profile.IsActive && s.Profile.EducationTrack!.IsActive, s.Name))
                .ToListAsync();
            var trackCycles = await db.EducationTrackCycles.AsNoTracking().Select(t => new { t.EducationTrackId, t.EducationCycleId }).ToListAsync();
            var regimes = await db.StudyRegimes.AsNoTracking().Select(r => new { r.Id, r.Code, r.Name, r.IsActive }).ToListAsync();
            return new ClassRules
            {
                Levels = levels.ToDictionary(l => l.Id, l => new Level(l.Id, l.EducationCycleId, l.Cycle, l.ShortName, l.GradeNumber,
                    l.IsActive && l.CycleActive, l.DisplayOrder, defaults.TryGetValue(l.Id, out var s) ? s : null)),
                Specs = specs.ToDictionary(s => s.Id),
                TrackCycles = trackCycles.Select(t => (t.EducationTrackId, t.EducationCycleId)).ToHashSet(),
                Regimes = regimes.ToDictionary(r => r.Id, r => new Regime(r.Id, r.Name, StudyRegimes.Kind(r.Code, r.Name), r.IsActive)),
                Subjects = await db.Subjects.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.IsActive),
                Shifts = await db.Shifts.AsNoTracking().Where(s => s.SchoolYearId == yearId)
                    .ToDictionaryAsync(s => s.Id, s => new ShiftInfo(s.Id, s.Name, s.IsActive)),
                Rooms = await db.Rooms.AsNoTracking().ToDictionaryAsync(r => r.Id, r => new Room(r.Id, r.Code, r.Capacity, r.IsActive)),
                EligibleTeachers = (await EligibleTeachersQuery(db, yearId).ToListAsync()).ToHashSet()
            };
        }

        /// <summary>Teachers that may be form teachers in the year: active in the institution, with an active yearly configuration.</summary>
        public static IQueryable<int> EligibleTeachersQuery(ApplicationDbContext db, int yearId) =>
            db.TeacherInstitutions.Where(t => t.IsActive && t.YearSettings.Any(y => y.SchoolYearId == yearId && y.IsActive)).Select(t => t.Id);

        /// <summary>Does the cycle use specializations (a track of the cycle has at least one active specialization)?</summary>
        public bool CycleUsesSpecializations(int cycleId) =>
            Specs.Values.Any(s => s.IsActive && TrackCycles.Contains((s.TrackId, cycleId)));

        public RegimeKind KindOf(int? regimeId) => regimeId != null && Regimes.TryGetValue(regimeId.Value, out var r) ? r.Kind : RegimeKind.Normal;

        /// <summary>Default shift of the level, or null.</summary>
        public int? DefaultShift(int levelId) => Levels.TryGetValue(levelId, out var l) ? l.DefaultShiftId : null;

        public string DisplayName(int levelId, string suffix) =>
            Levels.TryGetValue(levelId, out var l) ? $"{l.ShortName} {suffix}" : suffix;

        /// <summary>The broken rules of a class (empty = valid). <paramref name="existing"/> = the stored class on edit.</summary>
        public List<ClassRuleError> Check(ClassCandidate c, StudentClass? existing = null)
        {
            var errors = new List<ClassRuleError>();
            void Add(string field, string key, params object[] args) => errors.Add(new ClassRuleError(field, new ServiceMessage(key, args)));

            if (!Levels.TryGetValue(c.GradeLevelId, out var level) || !level.IsActive && existing?.GradeLevelId != c.GradeLevelId)
            {
                Add("GradeLevelId", LevelMissing);
                return errors;
            }
            if (string.IsNullOrEmpty(c.Suffix) || c.Suffix.Length > Data.Configurations.Classes.ClassLimits.Suffix || !c.Suffix.All(char.IsAsciiLetterOrDigit))
                Add("Suffix", SuffixInvalid);
            if (c.SpecializationId != null)
            {
                if (!Specs.TryGetValue(c.SpecializationId.Value, out var spec) || !spec.IsActive && existing?.SpecializationId != c.SpecializationId)
                    Add("SpecializationId", SpecMissing);
                else if (!TrackCycles.Contains((spec.TrackId, level.CycleId)))
                    Add("SpecializationId", SpecOutsideCycle, spec.Name, level.CycleName);
            }
            if (c.StudyRegimeId != null && (!Regimes.TryGetValue(c.StudyRegimeId.Value, out var regime) || !regime.IsActive && existing?.StudyRegimeId != c.StudyRegimeId))
                Add("StudyRegimeId", RegimeMissing);
            if (c.IntensiveSubjectId != null && (!Subjects.TryGetValue(c.IntensiveSubjectId.Value, out var subjectActive) || !subjectActive && existing?.IntensiveSubjectId != c.IntensiveSubjectId))
                Add("IntensiveSubjectId", SubjectMissing);
            if (!Shifts.TryGetValue(c.ShiftId, out var shift) || !shift.IsActive && existing?.ShiftId != c.ShiftId)
                Add("ShiftId", ShiftMissing);
            if (c.HomeRoomId != null)
            {
                var unchanged = existing?.HomeRoomId == c.HomeRoomId;
                if (!Rooms.TryGetValue(c.HomeRoomId.Value, out var room) || !room.IsActive && !unchanged)
                    Add("HomeRoomId", RoomMissing);
                else if (room.Capacity < c.StudentCount && !(unchanged && existing!.StudentCount == c.StudentCount))
                    Add("HomeRoomId", RoomTooSmall, room.Code, room.Capacity, c.StudentCount);
            }
            if (c.FormTeacherInstitutionId != null && !EligibleTeachers.Contains(c.FormTeacherInstitutionId.Value)
                && existing?.FormTeacherInstitutionId != c.FormTeacherInstitutionId)
                Add("FormTeacherInstitutionId", TeacherNotEligible);
            return errors;
        }
    }
}
