using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Classes
{
    /// <summary>
    /// Who attends an activity: the whole class (no set, no group) or one group of a set of the class.
    /// </summary>
    public sealed record StudentAudience(int ClassId, int? GroupSetId = null, int? GroupId = null)
    {
        public bool IsWholeClass => GroupId == null;
        public static StudentAudience Class(int classId) => new(classId);
        public static StudentAudience Group(int classId, int setId, int groupId) => new(classId, setId, groupId);
    }

    public enum AudienceRelation
    {
        /// <summary>Different classes: the students never overlap.</summary>
        DifferentClasses,
        /// <summary>The same audience twice (same class, or same group).</summary>
        Same,
        /// <summary>A whole-class activity and a group of that class.</summary>
        ClassAndGroup,
        /// <summary>Two groups of the same set: different students, they may work at the same time.</summary>
        SameSet,
        /// <summary>Groups of different sets of the same class: they may share students.</summary>
        DifferentSets
    }

    /// <summary>A problem of the numbers of a set (complete sets must add up to the class).</summary>
    public sealed record GroupSetProblem(int SetId, string SetName, int GroupTotal, int ClassCount, string MessageKey)
    {
        public object[] Args => new object[] { SetName, GroupTotal, ClassCount };
    }

    /// <summary>
    /// Student conflicts of the groups (the teacher and room conflicts are checked separately). Used by the class
    /// pages now and, later, by the timetable validator and generator.
    /// </summary>
    public interface IStudentGroupConflictService
    {
        /// <summary>Can the two audiences have activities at the same time? (true = conflict)</summary>
        bool Conflicts(StudentAudience a, StudentAudience b);
        AudienceRelation Relation(StudentAudience a, StudentAudience b);
        /// <summary>Audience of a group, read from the database (the set and the class of the group).</summary>
        Task<StudentAudience?> GroupAudienceAsync(int groupId);
        /// <summary>The sets of a class whose numbers do not match the class (or a new class count).</summary>
        Task<IReadOnlyList<GroupSetProblem>> CheckSetsAsync(int classId, int? classCount = null);
    }

    public class StudentGroupConflictService : IStudentGroupConflictService
    {
        public const string SetIncomplete = "The groups of the set {0} have {1} students, the class has {2}.";
        public const string SetTooLarge = "The groups of the set {0} have {1} students, more than the {2} of the class.";

        private readonly ApplicationDbContext _db;

        public StudentGroupConflictService(ApplicationDbContext db) => _db = db;

        public static AudienceRelation RelationOf(StudentAudience a, StudentAudience b)
        {
            if (a.ClassId != b.ClassId) return AudienceRelation.DifferentClasses;
            if (a.IsWholeClass && b.IsWholeClass) return AudienceRelation.Same;
            if (a.IsWholeClass || b.IsWholeClass) return AudienceRelation.ClassAndGroup;
            if (a.GroupId == b.GroupId) return AudienceRelation.Same;
            return a.GroupSetId == b.GroupSetId ? AudienceRelation.SameSet : AudienceRelation.DifferentSets;
        }

        public static bool ConflictOf(StudentAudience a, StudentAudience b) =>
            RelationOf(a, b) is AudienceRelation.Same or AudienceRelation.ClassAndGroup or AudienceRelation.DifferentSets;

        public AudienceRelation Relation(StudentAudience a, StudentAudience b) => RelationOf(a, b);
        public bool Conflicts(StudentAudience a, StudentAudience b) => ConflictOf(a, b);

        public Task<StudentAudience?> GroupAudienceAsync(int groupId) =>
            _db.StudentGroups.AsNoTracking().Where(g => g.Id == groupId)
                .Select(g => new StudentAudience(g.StudentClassId, g.StudentGroupSetId, g.Id)).FirstOrDefaultAsync();

        /// <summary>Numbers rule: a complete set adds up to the class; no set exceeds it. Inactive groups and sets are ignored.</summary>
        public static GroupSetProblem? Check(int setId, string setName, bool coversWholeClass, IEnumerable<int> activeCounts, int classCount)
        {
            var total = activeCounts.Sum();
            if (total > classCount) return new GroupSetProblem(setId, setName, total, classCount, SetTooLarge);
            if (coversWholeClass && total != classCount) return new GroupSetProblem(setId, setName, total, classCount, SetIncomplete);
            return null;
        }

        public async Task<IReadOnlyList<GroupSetProblem>> CheckSetsAsync(int classId, int? classCount = null)
        {
            var cls = await _db.StudentClasses.AsNoTracking().Where(c => c.Id == classId).Select(c => (int?)c.StudentCount).FirstOrDefaultAsync();
            if (cls == null) return new List<GroupSetProblem>();
            var count = classCount ?? cls.Value;
            var sets = await _db.StudentGroupSets.AsNoTracking().Where(s => s.StudentClassId == classId && s.IsActive)
                .Select(s => new { s.Id, s.Name, s.CoversWholeClass, Counts = s.Groups.Where(g => g.IsActive).Select(g => (int)g.StudentCount).ToList() })
                .ToListAsync();
            return sets.OrderBy(s => s.Name).Select(s => Check(s.Id, s.Name, s.CoversWholeClass, s.Counts, count))
                .Where(p => p != null).Select(p => p!).ToList();
        }
    }
}
