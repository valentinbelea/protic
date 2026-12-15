using System;
using System.Collections.Generic;
using DocumentPortal.Models.Infrastructure;
using DocumentPortal.Models.Subjects;
using DocumentPortal.Services.Subjects;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace DocumentPortal.ViewModels.Subjects
{
    public static class SubjectTabs
    {
        public const string Subjects = "subjects";
        public const string Activities = "activities";
        public const string Compatibility = "compat";

        public static string Normalize(string? tab) => tab is Activities or Compatibility ? tab : Subjects;
    }

    public static class SubjectDisplay
    {
        public static string Difficulty(DifficultyLevel level) => level switch
        {
            DifficultyLevel.Low => "Difficulty: low",
            DifficultyLevel.High => "Difficulty: high",
            _ => "Difficulty: medium"
        };

        public static string Level(RoomRequirementLevel level) => level switch
        {
            RoomRequirementLevel.Mandatory => "Mandatory",
            RoomRequirementLevel.Preferred => "Preferred",
            _ => "Allowed"
        };

        /// <summary>Css modifier and icon of a compatibility level (state is never shown by color alone).</summary>
        public static string LevelCss(RoomRequirementLevel level) => level switch
        {
            RoomRequirementLevel.Mandatory => "mandatory",
            RoomRequirementLevel.Preferred => "preferred",
            _ => "allowed"
        };

        public static string LevelIcon(RoomRequirementLevel level) => level switch
        {
            RoomRequirementLevel.Mandatory => "bi-exclamation-octagon-fill",
            RoomRequirementLevel.Preferred => "bi-star-fill",
            _ => "bi-check-lg"
        };
    }

    public class SubjectPageModel
    {
        public string Tab { get; set; } = SubjectTabs.Subjects;
        public SubjectPermissions Permissions { get; set; } = null!;
        public SubjectFilter Filter { get; set; } = new();
        public SubjectListResult? Subjects { get; set; }
        public IReadOnlyList<ActivityTypeListItem>? ActivityTypes { get; set; }
        public IReadOnlyList<RoomType> RoomTypes { get; set; } = Array.Empty<RoomType>();
        public CompatibilityMatrix? Matrix { get; set; }
    }

    public class SubjectFormModel
    {
        public int? Id { get; set; }
        /// <summary>Subject whose activities and room rules are copied (Duplicate).</summary>
        public int? SourceId { get; set; }
        public SubjectInput Input { get; set; } = new();
        public string? RowVersion { get; set; }
        [BindNever, ValidateNever]
        public string? SourceName { get; set; }
        [BindNever, ValidateNever]
        public IReadOnlyList<ActivityType> ActivityTypes { get; set; } = Array.Empty<ActivityType>();
    }

    public class ActivityTypeFormModel
    {
        public int? Id { get; set; }
        public ActivityTypeInput Input { get; set; } = new();
        public string? RowVersion { get; set; }
        /// <summary>Platform administration page (system types) instead of the institution page.</summary>
        [BindNever]
        public bool System { get; set; }
    }

    public class RoomCheckFormModel
    {
        public RoomCheckInput Input { get; set; } = new();
        [BindNever, ValidateNever]
        public IReadOnlyList<SubjectListItem> Subjects { get; set; } = Array.Empty<SubjectListItem>();
        [BindNever, ValidateNever]
        public RoomCheckResult? Result { get; set; }
    }

    public class CatalogInput
    {
        public List<string> Selected { get; set; } = new();
    }

    public class CatalogFormModel
    {
        public CatalogInput Input { get; set; } = new();
        [BindNever, ValidateNever]
        public IReadOnlyList<CatalogPreviewItem> Items { get; set; } = Array.Empty<CatalogPreviewItem>();
    }

    public class SystemActivityTypesPageModel
    {
        public IReadOnlyList<ActivityTypeListItem> Items { get; set; } = Array.Empty<ActivityTypeListItem>();
    }
}
