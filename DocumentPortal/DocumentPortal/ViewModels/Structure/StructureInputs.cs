using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using DocumentPortal.Data.Configurations.Structure;
using DocumentPortal.Models.Structure;

namespace DocumentPortal.ViewModels.Structure
{
    internal static class Text
    {
        public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        public static string Code(string? value) => (value ?? string.Empty).Trim().ToUpperInvariant();
    }

    /// <summary>Code, name, description and order: the fields every nomenclature of the structure has.</summary>
    public abstract class NomenclatureInput
    {
        [Display(Name = "Code")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(StructureLimits.Code, ErrorMessage = "The {0} field must have at most {1} characters.")]
        [RegularExpression("^[A-Za-z0-9_-]+$", ErrorMessage = "The code may contain only letters, digits, '-' and '_'.")]
        public string Code { get; set; } = string.Empty;

        [Display(Name = "Name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(StructureLimits.Name, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Name { get; set; } = string.Empty;

        [Display(Name = "Description")]
        [StringLength(StructureLimits.Description, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? Description { get; set; }

        /// <summary>Empty = after the last item.</summary>
        [Display(Name = "Display order")]
        [Range(0, StructureLimits.MaxDisplayOrder, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? DisplayOrder { get; set; }

        public virtual void Normalize()
        {
            Code = Text.Code(Code);
            Name = (Name ?? string.Empty).Trim();
            Description = Text.Clean(Description);
        }
    }

    public class EducationCycleInput
    {
        [Display(Name = "Code")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(StructureLimits.Code, ErrorMessage = "The {0} field must have at most {1} characters.")]
        [RegularExpression("^[A-Za-z0-9_-]+$", ErrorMessage = "The code may contain only letters, digits, '-' and '_'.")]
        public string Code { get; set; } = string.Empty;

        [Display(Name = "Name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(StructureLimits.Name, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Name { get; set; } = string.Empty;

        /// <summary>0 = preparatory class.</summary>
        [Display(Name = "From grade")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [Range(GradeNames.MinGrade, GradeNames.MaxGrade, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? GradeFrom { get; set; }

        [Display(Name = "To grade")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [Range(GradeNames.MinGrade, GradeNames.MaxGrade, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? GradeTo { get; set; }

        [Display(Name = "Display order")]
        [Range(0, StructureLimits.MaxDisplayOrder, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? DisplayOrder { get; set; }

        [Display(Name = "Color")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [RegularExpression("^#[0-9A-Fa-f]{6}$", ErrorMessage = "The color must be a hex code such as #DCE8FB.")]
        public string Color { get; set; } = "#DCE8FB";

        /// <summary>When the interval changes: deactivate the levels left outside it (they are never deleted).</summary>
        public bool DeactivateOutside { get; set; } = true;

        public void Normalize()
        {
            Code = Text.Code(Code);
            Name = (Name ?? string.Empty).Trim();
            Color = (Color ?? string.Empty).Trim().ToUpperInvariant();
        }
    }

    public class GradeLevelInput
    {
        [Display(Name = "Name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(StructureLimits.GradeDisplayName, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string DisplayName { get; set; } = string.Empty;

        [Display(Name = "Short name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(StructureLimits.GradeShortName, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string ShortName { get; set; } = string.Empty;

        [Display(Name = "Display order")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [Range(0, StructureLimits.MaxDisplayOrder, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? DisplayOrder { get; set; }

        public void Normalize()
        {
            DisplayName = (DisplayName ?? string.Empty).Trim();
            ShortName = (ShortName ?? string.Empty).Trim();
        }
    }

    public class EducationTrackInput : NomenclatureInput
    {
        /// <summary>Cycles that use the track (none = not tied to a cycle yet).</summary>
        public List<int> CycleIds { get; set; } = new();
    }

    public class ProfileInput : NomenclatureInput
    {
        [Display(Name = "Track")]
        [Required(ErrorMessage = "The {0} field is required.")]
        public int? EducationTrackId { get; set; }
    }

    public class SpecializationInput : NomenclatureInput
    {
        [Display(Name = "Profile")]
        [Required(ErrorMessage = "The {0} field is required.")]
        public int? ProfileId { get; set; }

        [Display(Name = "Short name")]
        [StringLength(StructureLimits.SpecializationShortName, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? ShortName { get; set; }

        public override void Normalize()
        {
            base.Normalize();
            ShortName = Text.Clean(ShortName);
        }
    }

    public class StudyRegimeInput : NomenclatureInput
    {
    }

    /// <summary>Predefined structure to create (the existing codes are kept, never overwritten).</summary>
    public class QuickSetupInput
    {
        public bool Primary { get; set; }
        public bool LowerSecondary { get; set; }
        public bool HighSchool { get; set; }
        public bool TheoreticalTrack { get; set; }
        public bool TechnologicalTrack { get; set; }
        public bool VocationalTrack { get; set; }
        public bool StudyRegimes { get; set; }

        public bool Any => Primary || LowerSecondary || HighSchool || TheoreticalTrack || TechnologicalTrack || VocationalTrack || StudyRegimes;
    }
}
