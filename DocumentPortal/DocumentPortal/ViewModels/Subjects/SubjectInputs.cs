using System.Linq;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using DocumentPortal.Data.Configurations.Subjects;

namespace DocumentPortal.ViewModels.Subjects
{
    internal static class SubjectText
    {
        public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        public static string Code(string? value) => (value ?? string.Empty).Trim().ToUpperInvariant();
    }

    public class SubjectInput
    {
        [Display(Name = "Code")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(SubjectLimits.Code, ErrorMessage = "The {0} field must have at most {1} characters.")]
        [RegularExpression("^[A-Za-z0-9_-]+$", ErrorMessage = "The code may contain only letters, digits, '-' and '_'.")]
        public string Code { get; set; } = string.Empty;

        [Display(Name = "Name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(SubjectLimits.Name, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Name { get; set; } = string.Empty;

        [Display(Name = "Abbreviation")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(SubjectLimits.Abbreviation, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Abbreviation { get; set; } = string.Empty;

        [Display(Name = "Description")]
        [StringLength(SubjectLimits.Description, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? Description { get; set; }

        [Display(Name = "Difficulty level")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [Range(1, 3, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? DifficultyLevel { get; set; } = 2;

        [Display(Name = "Color")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [RegularExpression("^#[0-9A-Fa-f]{6}$", ErrorMessage = "The color must be a hex code such as #DCE8FB.")]
        public string Color { get; set; } = "#DCE8FB";

        [Display(Name = "Display order")]
        [Range(0, SubjectLimits.MaxDisplayOrder, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? DisplayOrder { get; set; }

        /// <summary>Activity types the subject is taught with (an active subject needs at least one active type).</summary>
        [Display(Name = "Activity types")]
        public List<int> ActivityTypeIds { get; set; } = new();

        public void Normalize()
        {
            Code = SubjectText.Code(Code);
            Name = (Name ?? string.Empty).Trim();
            Abbreviation = (Abbreviation ?? string.Empty).Trim();
            Description = SubjectText.Clean(Description);
            Color = (Color ?? string.Empty).Trim().ToUpperInvariant();
            ActivityTypeIds = (ActivityTypeIds ?? new()).Distinct().ToList();
        }
    }

    public class ActivityTypeInput
    {
        [Display(Name = "Code")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(SubjectLimits.Code, ErrorMessage = "The {0} field must have at most {1} characters.")]
        [RegularExpression("^[A-Za-z0-9_-]+$", ErrorMessage = "The code may contain only letters, digits, '-' and '_'.")]
        public string Code { get; set; } = string.Empty;

        [Display(Name = "Name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(SubjectLimits.Name, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Name { get; set; } = string.Empty;

        [Display(Name = "Abbreviation")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(SubjectLimits.Abbreviation, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Abbreviation { get; set; } = string.Empty;

        [Display(Name = "Description")]
        [StringLength(SubjectLimits.Description, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? Description { get; set; }

        [Display(Name = "Display order")]
        [Range(0, SubjectLimits.MaxDisplayOrder, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? DisplayOrder { get; set; }

        public void Normalize()
        {
            Code = SubjectText.Code(Code);
            Name = (Name ?? string.Empty).Trim();
            Abbreviation = (Abbreviation ?? string.Empty).Trim();
            Description = SubjectText.Clean(Description);
        }
    }

    public class SubjectFilter
    {
        public string? Search { get; set; }
        public int? ActivityTypeId { get; set; }
        public int? RoomTypeId { get; set; }
        public int? Difficulty { get; set; }
        /// <summary>"active", "inactive" or empty (all).</summary>
        public string? Status { get; set; }
        /// <summary>Only subjects without any room compatibility rule.</summary>
        public bool WithoutRules { get; set; }

        public bool Any => !string.IsNullOrWhiteSpace(Search) || ActivityTypeId != null || RoomTypeId != null || Difficulty != null
                           || !string.IsNullOrEmpty(Status) || WithoutRules;
    }

    /// <summary>One rule of the compatibility matrix as posted by the page.</summary>
    public class CompatibilityRuleInput
    {
        public int RoomTypeId { get; set; }
        public byte Level { get; set; }
        public bool RequiresEquippedSeat { get; set; }
    }

    /// <summary>
    /// New state of one row of the matrix: the general rules of a subject (ActivityTypeId null) or the rules of one
    /// of its activities. Only the room types listed in RoomTypeIds (the columns shown) are replaced; rules of room
    /// types not shown are kept. Inherit (activities only) removes all the rules of the activity.
    /// </summary>
    public class CompatibilityRowInput
    {
        public int SubjectId { get; set; }
        public int? ActivityTypeId { get; set; }
        public bool Inherit { get; set; }
        public List<int> RoomTypeIds { get; set; } = new();
        public List<CompatibilityRuleInput> Rules { get; set; } = new();

        public string Key => $"{SubjectId}-{ActivityTypeId?.ToString() ?? "g"}";
    }

    public class CompatibilitySaveInput
    {
        public List<CompatibilityRowInput> Rows { get; set; } = new();
    }

    public class RoomCheckInput
    {
        [Display(Name = "Subject")]
        [Required(ErrorMessage = "The {0} field is required.")]
        public int? SubjectId { get; set; }

        /// <summary>Empty = an activity without specific rules (general rules of the subject).</summary>
        [Display(Name = "Activity type")]
        public int? ActivityTypeId { get; set; }

        [Display(Name = "Number of students")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [Range(1, 2000, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? StudentCount { get; set; } = 25;
    }
}
