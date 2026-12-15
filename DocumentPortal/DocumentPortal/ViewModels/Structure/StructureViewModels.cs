using System;
using System.Collections.Generic;
using DocumentPortal.Services.Structure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace DocumentPortal.ViewModels.Structure
{
    public static class StructureTabs
    {
        public const string Cycles = "cycles";
        public const string Tracks = "tracks";
        public const string Profiles = "profiles";
        public const string Specializations = "specializations";
        public const string Regimes = "regimes";

        public static string Normalize(string? tab) => tab is Tracks or Profiles or Specializations or Regimes ? tab : Cycles;
    }

    /// <summary>Filters of the profile and specialization tabs.</summary>
    public class StructureFilter
    {
        public int? TrackId { get; set; }
        public int? ProfileId { get; set; }
    }

    public class StructurePageModel
    {
        public string Tab { get; set; } = StructureTabs.Cycles;
        public StructurePermissions Permissions { get; set; } = null!;
        public StructureFilter Filter { get; set; } = new();
        public IReadOnlyList<EducationCycleListItem>? Cycles { get; set; }
        public IReadOnlyList<EducationTrackListItem>? Tracks { get; set; }
        public IReadOnlyList<ProfileListItem>? Profiles { get; set; }
        public IReadOnlyList<SpecializationListItem>? Specializations { get; set; }
        public IReadOnlyList<StudyRegimeListItem>? Regimes { get; set; }
        /// <summary>Profiles offered by the specialization filter (of the chosen track, if any).</summary>
        public IReadOnlyList<ProfileListItem> FilterProfiles { get; set; } = Array.Empty<ProfileListItem>();
    }

    public class EducationCycleFormModel
    {
        public int? Id { get; set; }
        public EducationCycleInput Input { get; set; } = new();
        public string? RowVersion { get; set; }
        /// <summary>Interval whose effect on the levels the user has seen ("from-to"); a different interval is previewed first.</summary>
        public string? ConfirmedRange { get; set; }
        [BindNever, ValidateNever]
        public GradeRangePreview? Preview { get; set; }

        public static string Range(int? from, int? to) => $"{from}-{to}";
    }

    public class GradeLevelFormModel
    {
        public int Id { get; set; }
        public GradeLevelInput Input { get; set; } = new();
        public string? RowVersion { get; set; }
        [BindNever, ValidateNever]
        public string CycleName { get; set; } = string.Empty;
        [BindNever]
        public int GradeNumber { get; set; }
    }

    public class EducationTrackFormModel
    {
        public int? Id { get; set; }
        public EducationTrackInput Input { get; set; } = new();
        public string? RowVersion { get; set; }
        [BindNever, ValidateNever]
        public IReadOnlyList<EducationCycleListItem> Cycles { get; set; } = Array.Empty<EducationCycleListItem>();
    }

    public class ProfileFormModel
    {
        public int? Id { get; set; }
        public ProfileInput Input { get; set; } = new();
        public string? RowVersion { get; set; }
        [BindNever, ValidateNever]
        public IReadOnlyList<EducationTrackListItem> Tracks { get; set; } = Array.Empty<EducationTrackListItem>();
    }

    public class SpecializationFormModel
    {
        public int? Id { get; set; }
        public SpecializationInput Input { get; set; } = new();
        public string? RowVersion { get; set; }
        [BindNever, ValidateNever]
        public IReadOnlyList<ProfileListItem> Profiles { get; set; } = Array.Empty<ProfileListItem>();
    }

    public class StudyRegimeFormModel
    {
        public int? Id { get; set; }
        public StudyRegimeInput Input { get; set; } = new();
        public string? RowVersion { get; set; }
    }

    public class QuickSetupModel
    {
        public QuickSetupInput Input { get; set; } = new();
        [BindNever, ValidateNever]
        public QuickSetupResult? Preview { get; set; }
    }
}

namespace DocumentPortal.ViewModels.Structure
{
    /// <summary>Edit button and "More" menu (activate / deactivate / delete) of a structure row.</summary>
    public sealed record StructureRowActions(
        string Controller, int Id, bool IsActive, bool CanDelete, string DeactivateConfirm, string DeleteConfirm, string? DeleteBlocked = null);
}
