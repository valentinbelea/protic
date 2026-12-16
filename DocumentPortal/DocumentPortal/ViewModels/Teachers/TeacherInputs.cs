using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using DocumentPortal.Data.Configurations.Teachers;

namespace DocumentPortal.ViewModels.Teachers
{
    internal static class TeacherText
    {
        public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>Values of a teacher for one school year (dialog tab C, norms grid, copy). Null = not specified.</summary>
    public class TeacherYearInput
    {
        [Display(Name = "Employment type")]
        [Range(1, 5, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? EmploymentType { get; set; }

        [Display(Name = "Teaching norm (hours/week)")]
        [Range(0, TeacherLimits.MaxWeeklyHours, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public decimal? TeachingNormHours { get; set; }

        [Display(Name = "Max. hours/week")]
        [Range(0.5, TeacherLimits.MaxWeeklyHours, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public decimal? MaxWeeklyHours { get; set; }

        [Display(Name = "Min. hours/day")]
        [Range(1, TeacherLimits.MaxDailyHours, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? MinDailyHours { get; set; }

        [Display(Name = "Max. hours/day")]
        [Range(1, TeacherLimits.MaxDailyHours, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? MaxDailyHours { get; set; }

        [Display(Name = "Max. gaps/day")]
        [Range(0, TeacherLimits.MaxGapsPerDay, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? MaxGapsPerDay { get; set; }

        [Display(Name = "Max. gaps/week")]
        [Range(0, TeacherLimits.MaxGapsPerWeek, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? MaxGapsPerWeek { get; set; }

        [Display(Name = "Desired free days")]
        [Range(0, TeacherLimits.MaxFreeDays, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? DesiredFreeDays { get; set; }

        [Display(Name = "Active in the school year")]
        public bool IsActive { get; set; } = true;

        [Display(Name = "Notes")]
        [StringLength(TeacherLimits.Notes, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? Notes { get; set; }

        public bool IsEmpty => EmploymentType == null && TeachingNormHours == null && MaxWeeklyHours == null && MinDailyHours == null
                               && MaxDailyHours == null && MaxGapsPerDay == null && MaxGapsPerWeek == null && DesiredFreeDays == null
                               && Notes == null && IsActive;

        public void Normalize() => Notes = TeacherText.Clean(Notes);
    }

    public class TeacherInput
    {
        [Display(Name = "Last name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(TeacherLimits.Name, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string LastName { get; set; } = string.Empty;

        [Display(Name = "First name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(TeacherLimits.Name, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string FirstName { get; set; } = string.Empty;

        [Display(Name = "Title (teacher)")]
        [StringLength(TeacherLimits.Title, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? Title { get; set; }

        [Display(Name = "Code")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(TeacherLimits.ShortCode, ErrorMessage = "The {0} field must have at most {1} characters.")]
        [RegularExpression("^[A-Za-z0-9_-]+$", ErrorMessage = "The code may contain only letters, digits, '-' and '_'.")]
        public string ShortCode { get; set; } = string.Empty;

        [Display(Name = "Compact name")]
        [StringLength(TeacherLimits.DisplayName, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? DisplayName { get; set; }

        [Display(Name = "Email")]
        [StringLength(TeacherLimits.Email, ErrorMessage = "The {0} field must have at most {1} characters.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        public string? Email { get; set; }

        [Display(Name = "Phone")]
        [StringLength(TeacherLimits.Phone, ErrorMessage = "The {0} field must have at most {1} characters.")]
        [RegularExpression(@"^[0-9+()./\- ]+$", ErrorMessage = "Enter a valid phone number.")]
        public string? Phone { get; set; }

        [Display(Name = "Color")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [RegularExpression("^#[0-9A-Fa-f]{6}$", ErrorMessage = "The color must be a hex code such as #DCE8FB.")]
        public string Color { get; set; } = "#DCE8FB";

        [Display(Name = "Associated user")]
        public int? UserId { get; set; }

        [Display(Name = "Notes")]
        [StringLength(TeacherLimits.Notes, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? Notes { get; set; }

        /// <summary>Subjects the teacher can teach (tab B).</summary>
        public List<int> SubjectIds { get; set; } = new();
        public int? PrimarySubjectId { get; set; }

        /// <summary>Norm for the selected school year (tab C); ignored when the year is closed.</summary>
        public TeacherYearInput Year { get; set; } = new();

        public void Normalize()
        {
            LastName = (LastName ?? string.Empty).Trim();
            FirstName = (FirstName ?? string.Empty).Trim();
            Title = TeacherText.Clean(Title);
            ShortCode = (ShortCode ?? string.Empty).Trim().ToUpperInvariant();
            DisplayName = TeacherText.Clean(DisplayName);
            Email = TeacherText.Clean(Email);
            Phone = TeacherText.Clean(Phone);
            Color = (Color ?? string.Empty).Trim().ToUpperInvariant();
            Notes = TeacherText.Clean(Notes);
            SubjectIds = (SubjectIds ?? new()).Distinct().ToList();
            if (PrimarySubjectId != null && !SubjectIds.Contains(PrimarySubjectId.Value)) SubjectIds.Add(PrimarySubjectId.Value);
            Year ??= new TeacherYearInput();
            Year.Normalize();
        }
    }

    public class TeacherFilter
    {
        public string? Search { get; set; }
        public int? SubjectId { get; set; }
        public int? EmploymentType { get; set; }
        /// <summary>"active", "inactive" or empty.</summary>
        public string? Status { get; set; }
        public bool WithoutNorm { get; set; }
        public bool WithoutSubjects { get; set; }
        /// <summary>"with", "without" or empty.</summary>
        public string? Account { get; set; }

        public bool Any => !string.IsNullOrWhiteSpace(Search) || SubjectId != null || EmploymentType != null
                           || !string.IsNullOrEmpty(Status) || WithoutNorm || WithoutSubjects || !string.IsNullOrEmpty(Account);
    }

    // ---- JSON posts (matrix, norms grid) ----

    public class TeacherSubjectsRowInput
    {
        public int TeacherInstitutionId { get; set; }
        /// <summary>Subjects (columns) the row decides about; the other associations are kept.</summary>
        public List<int> SubjectIds { get; set; } = new();
        public List<int> Associated { get; set; } = new();
        public int? PrimarySubjectId { get; set; }
    }

    public class TeacherSubjectsSaveInput
    {
        public List<TeacherSubjectsRowInput> Rows { get; set; } = new();
    }

    public class TeacherNormRowInput : TeacherYearInput
    {
        public int TeacherInstitutionId { get; set; }
        /// <summary>Base64 row version of the existing settings; null for a new row.</summary>
        public string? RowVersion { get; set; }
    }

    public class TeacherNormsSaveInput
    {
        public int SchoolYearId { get; set; }
        public List<TeacherNormRowInput> Rows { get; set; } = new();
    }

    public class TeacherCopyInput
    {
        public int SourceYearId { get; set; }
        public List<int> Selected { get; set; } = new();
        public bool Overwrite { get; set; }
        public bool ConfirmOverwrite { get; set; }
    }
}
