using System.Linq;
using System.Collections.Generic;

namespace DocumentPortal.Services.Structure
{
    public sealed record GradeLevelItem(
        int Id, byte GradeNumber, string DisplayName, string ShortName, int DisplayOrder, bool IsActive, bool InRange);

    public sealed record EducationCycleListItem(
        int Id, string Code, string Name, byte GradeFrom, byte GradeTo, int DisplayOrder, string Color, bool IsActive,
        IReadOnlyList<GradeLevelItem> Levels, IReadOnlyList<string> Tracks)
    {
        public int ActiveLevels => Levels.Count(l => l.IsActive);
    }

    public sealed record EducationTrackListItem(
        int Id, string Code, string Name, string? Description, int DisplayOrder, bool IsActive,
        IReadOnlyList<int> CycleIds, IReadOnlyList<string> Cycles, int Profiles, int ActiveProfiles, int ActiveSpecializations);

    public sealed record ProfileListItem(
        int Id, string Code, string Name, string? Description, int DisplayOrder, bool IsActive,
        int TrackId, string TrackName, bool TrackActive, int Specializations, int ActiveSpecializations);

    public sealed record SpecializationListItem(
        int Id, string Code, string Name, string? ShortName, string? Description, int DisplayOrder, bool IsActive,
        int ProfileId, string ProfileName, bool ProfileActive, int TrackId, string TrackName);

    public sealed record StudyRegimeListItem(
        int Id, string Code, string Name, string? Description, int DisplayOrder, bool IsActive);

    /// <summary>Effect of a new interval on the levels of a cycle (shown before saving).</summary>
    public sealed record GradeRangePreview(
        byte GradeFrom, byte GradeTo,
        IReadOnlyList<byte> Added,
        IReadOnlyList<GradeLevelItem> Reactivated,
        IReadOnlyList<GradeLevelItem> Outside)
    {
        public bool HasChanges => Added.Count > 0 || Reactivated.Count > 0 || Outside.Count > 0;
    }
}
