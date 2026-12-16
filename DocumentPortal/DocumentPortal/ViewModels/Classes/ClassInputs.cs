using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using DocumentPortal.Data.Configurations.Classes;
using DocumentPortal.Services.Classes;

namespace DocumentPortal.ViewModels.Classes
{
    /// <summary>Add/edit dialog of a class.</summary>
    public class ClassInput
    {
        [Display(Name = "Level")]
        [Required(ErrorMessage = "The {0} field is required.")]
        public int? GradeLevelId { get; set; }

        [Display(Name = "Suffix")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(ClassLimits.Suffix, ErrorMessage = "The {0} field must have at most {1} characters.")]
        [RegularExpression("^[A-Za-z0-9]+$", ErrorMessage = "The suffix may contain only letters and digits.")]
        public string Suffix { get; set; } = string.Empty;

        [Display(Name = "Number of students")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [Range(0, ClassLimits.MaxStudents, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? StudentCount { get; set; }

        [Display(Name = "Color")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [RegularExpression("^#[0-9A-Fa-f]{6}$", ErrorMessage = "The color must be a hex code such as #DCE8FB.")]
        public string Color { get; set; } = "#DCE8FB";

        [Display(Name = "Active")]
        public bool IsActive { get; set; } = true;

        [Display(Name = "Notes")]
        [StringLength(ClassLimits.Notes, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? Notes { get; set; }

        /// <summary>Only for the cascading selects of the dialog (the track and the profile follow from the specialization).</summary>
        [Display(Name = "Track")]
        public int? TrackId { get; set; }

        [Display(Name = "Profile")]
        public int? ProfileId { get; set; }

        [Display(Name = "Specialization")]
        public int? SpecializationId { get; set; }

        [Display(Name = "Study regime")]
        public int? StudyRegimeId { get; set; }

        [Display(Name = "Intensive subject")]
        public int? IntensiveSubjectId { get; set; }

        [Display(Name = "Teaching language")]
        [StringLength(ClassLimits.Language, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? TeachingLanguage { get; set; }

        /// <summary>Null = the default shift of the level (inherited, it follows the level).</summary>
        [Display(Name = "Shift")]
        public int? ShiftId { get; set; }

        [Display(Name = "Home room")]
        public int? HomeRoomId { get; set; }

        [Display(Name = "Form teacher")]
        public int? FormTeacherInstitutionId { get; set; }

        public void Normalize()
        {
            Suffix = ClassSuffixes.Normalize(Suffix);
            Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim();
            TeachingLanguage = string.IsNullOrWhiteSpace(TeachingLanguage) ? null : TeachingLanguage.Trim();
            Color = (Color ?? "#DCE8FB").Trim().ToUpperInvariant();
        }
    }

    public class ClassFilter
    {
        public string? Search { get; set; }
        public int? CycleId { get; set; }
        public int? LevelId { get; set; }
        public int? TrackId { get; set; }
        public int? ProfileId { get; set; }
        public int? SpecializationId { get; set; }
        public int? RegimeId { get; set; }
        public int? ShiftId { get; set; }
        public int? BuildingId { get; set; }
        public bool WithoutRoom { get; set; }
        public bool WithoutTeacher { get; set; }
        public bool Incomplete { get; set; }
        /// <summary>"active" (default), "inactive" or "all".</summary>
        public string? Status { get; set; }
        /// <summary>"cards" (default) or "table".</summary>
        public string? View { get; set; }
        public string? Sort { get; set; }
        public bool Desc { get; set; }

        public bool IsTable => View == "table";

        public bool Any => !string.IsNullOrWhiteSpace(Search) || CycleId != null || LevelId != null || TrackId != null || ProfileId != null
                           || SpecializationId != null || RegimeId != null || ShiftId != null || BuildingId != null
                           || WithoutRoom || WithoutTeacher || Incomplete || (Status != null && Status != "active");
    }

    // ---- Generation of classes ----

    /// <summary>One level of the "Generate classes" grid.</summary>
    public class GenerateLevelInput
    {
        public int GradeLevelId { get; set; }
        public bool Selected { get; set; }
        /// <summary>Final number of classes of the level (not the number to add).</summary>
        public int? DesiredTotal { get; set; }
        public int? StudentCount { get; set; }
        public int? ShiftId { get; set; }
        public int? SpecializationId { get; set; }
        public int? StudyRegimeId { get; set; }
    }

    /// <summary>One class of the generation preview.</summary>
    public class GenerateRowInput
    {
        public bool Selected { get; set; } = true;
        public int GradeLevelId { get; set; }
        public string Suffix { get; set; } = string.Empty;
        public int? StudentCount { get; set; }
        public int? SpecializationId { get; set; }
        public int? StudyRegimeId { get; set; }
        public int? ShiftId { get; set; }
        /// <summary>The shift is the default shift of the level (kept inherited).</summary>
        public bool ShiftInherited { get; set; }
        public int? HomeRoomId { get; set; }
        public int? FormTeacherInstitutionId { get; set; }
    }

    public class GenerateInput
    {
        public List<GenerateLevelInput> Levels { get; set; } = new();
        public List<GenerateRowInput> Rows { get; set; } = new();
        /// <summary>"" = level grid, "preview" = editable preview, "save".</summary>
        public string? Step { get; set; }
    }

    // ---- Groups ----

    public class GroupSetInput
    {
        [Display(Name = "Set name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(ClassLimits.SetName, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Name { get; set; } = string.Empty;

        [Display(Name = "Description")]
        [StringLength(ClassLimits.SetDescription, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? Description { get; set; }

        [Display(Name = "The groups cover the whole class")]
        public bool CoversWholeClass { get; set; } = true;

        [Display(Name = "Active")]
        public bool IsActive { get; set; } = true;

        /// <summary>Links "subject" or "subject:activity".</summary>
        public List<string> Subjects { get; set; } = new();

        public void Normalize()
        {
            Name = (Name ?? string.Empty).Trim();
            Description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim();
        }
    }

    public class GroupInput
    {
        [Display(Name = "Code")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(ClassLimits.GroupCode, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Code { get; set; } = string.Empty;

        [Display(Name = "Name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(ClassLimits.GroupName, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Name { get; set; } = string.Empty;

        [Display(Name = "Number of students")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [Range(0, ClassLimits.MaxStudents, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? StudentCount { get; set; }

        [Display(Name = "Group subject")]
        public int? SubjectId { get; set; }

        [Display(Name = "Color")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [RegularExpression("^#[0-9A-Fa-f]{6}$", ErrorMessage = "The color must be a hex code such as #DCE8FB.")]
        public string Color { get; set; } = "#DCE8FB";

        [Display(Name = "Active")]
        public bool IsActive { get; set; } = true;

        public void Normalize()
        {
            Code = (Code ?? string.Empty).Trim();
            Name = (Name ?? string.Empty).Trim();
            Color = (Color ?? "#DCE8FB").Trim().ToUpperInvariant();
        }
    }

    /// <summary>Counts of the groups of a set (drag of the separators or numeric editing).</summary>
    public class GroupCountsInput
    {
        public int SetId { get; set; }
        public string? RowVersion { get; set; }
        public List<GroupCountItem> Groups { get; set; } = new();
    }

    public class GroupCountItem
    {
        public int Id { get; set; }
        public int StudentCount { get; set; }
    }

    public class GenerateGroupsInput
    {
        [Display(Name = "Set name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(ClassLimits.SetName, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string SetName { get; set; } = string.Empty;

        public List<int> SubjectIds { get; set; } = new();

        [Display(Name = "Activity type")]
        public int? ActivityTypeId { get; set; }

        /// <summary>"count", "capacity" or "room".</summary>
        public string Mode { get; set; } = "count";

        [Display(Name = "Number of groups")]
        [Range(1, ClassLimits.MaxGroups, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? GroupCount { get; set; } = 2;

        [Display(Name = "Maximum students per group")]
        [Range(1, ClassLimits.MaxStudents, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? MaxPerGroup { get; set; }

        [Display(Name = "Room")]
        public int? RoomId { get; set; }

        [Display(Name = "Name prefix")]
        [StringLength(ClassLimits.GroupName - 3, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? Prefix { get; set; }

        [Display(Name = "Balanced distribution")]
        public bool Balanced { get; set; } = true;

        /// <summary>Replace an existing set with the same name (explicit confirmation).</summary>
        public bool ReplaceExisting { get; set; }

        /// <summary>Preview rows (edited before saving).</summary>
        public List<GeneratedGroupRow> Rows { get; set; } = new();

        public string? Step { get; set; }

        public void Normalize()
        {
            SetName = (SetName ?? string.Empty).Trim();
            Prefix = string.IsNullOrWhiteSpace(Prefix) ? null : Prefix.Trim();
        }
    }

    public class GeneratedGroupRow
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int StudentCount { get; set; }
        public int? SubjectId { get; set; }
    }

    // ---- Promotion ----

    public class PromotionOptions
    {
        public bool CopyStudentCount { get; set; } = true;
        public bool CopySpecialization { get; set; } = true;
        public bool CopyRegime { get; set; } = true;
        public bool CopyFormTeacher { get; set; } = true;
        public bool CopyHomeRoom { get; set; }
        public bool CopyGroups { get; set; } = true;
    }

    public class PromotionRowInput
    {
        public int SourceClassId { get; set; }
        public bool Selected { get; set; } = true;
        public string Suffix { get; set; } = string.Empty;
        /// <summary>Null = the default shift of the target level.</summary>
        public int? ShiftId { get; set; }
    }

    public class PromotionInput
    {
        public int? SourceYearId { get; set; }
        public PromotionOptions Options { get; set; } = new();
        public List<PromotionRowInput> Rows { get; set; } = new();
        public string? Step { get; set; }
    }

    public class RoomAssignInput
    {
        public int ClassId { get; set; }
        /// <summary>Null = no home room.</summary>
        public int? RoomId { get; set; }
    }
}
