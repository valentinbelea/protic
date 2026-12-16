using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using DocumentPortal.Data.Configurations.Shifts;

namespace DocumentPortal.ViewModels.Shifts
{
    public enum RegenerationMode
    {
        /// <summary>Manually edited slots stay as fixed points (default).</summary>
        KeepManual = 0,
        /// <summary>Every slot is generated again from the parameters.</summary>
        Full = 1
    }

    public class ShiftBreakInput
    {
        [Display(Name = "After lesson")]
        public int? AfterLessonNo { get; set; }

        [Display(Name = "Duration (min)")]
        public int? DurationMinutes { get; set; }

        [Display(Name = "Break name")]
        [StringLength(ShiftLimits.BreakName, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? Name { get; set; }

        public bool IsEmpty => AfterLessonNo == null && DurationMinutes == null && string.IsNullOrWhiteSpace(Name);
    }

    /// <summary>Shift dialog (add, edit, duplicate).</summary>
    public class ShiftInput
    {
        [Display(Name = "Code")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(ShiftLimits.Code, ErrorMessage = "The {0} field must have at most {1} characters.")]
        [RegularExpression("^[A-Za-z0-9_-]+$", ErrorMessage = "The code may contain only letters, digits, '-' and '_'.")]
        public string Code { get; set; } = string.Empty;

        [Display(Name = "Name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(ShiftLimits.Name, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Name { get; set; } = string.Empty;

        [Display(Name = "Color")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [RegularExpression("^#[0-9A-Fa-f]{6}$", ErrorMessage = "The color must be a hex code such as #DCE8FB.")]
        public string Color { get; set; } = "#DCE8FB";

        [Display(Name = "Start time")]
        [Required(ErrorMessage = "The {0} field is required.")]
        public TimeOnly? StartTime { get; set; } = new TimeOnly(8, 0);

        [Display(Name = "Lesson duration (min)")]
        [Required(ErrorMessage = "The {0} field is required.")]
        public int? LessonDurationMinutes { get; set; } = 50;

        [Display(Name = "Break duration (min)")]
        [Required(ErrorMessage = "The {0} field is required.")]
        public int? BreakDurationMinutes { get; set; } = 10;

        [Display(Name = "Number of lessons")]
        [Required(ErrorMessage = "The {0} field is required.")]
        public int? MaxLessonsPerDay { get; set; } = 7;

        [Display(Name = "Display order")]
        [Range(0, ShiftLimits.MaxDisplayOrder, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? DisplayOrder { get; set; }

        [Display(Name = "Notes")]
        [StringLength(ShiftLimits.Notes, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? Notes { get; set; }

        public List<ShiftBreakInput> SpecialBreaks { get; set; } = new();

        /// <summary>Edit only: how the existing standard slots are regenerated.</summary>
        public RegenerationMode RegenerationMode { get; set; }

        /// <summary>Edit only: the custom day programs are replaced by the standard program (explicit confirmation).</summary>
        public bool ResetCustomDays { get; set; }

        public void Normalize()
        {
            Code = (Code ?? string.Empty).Trim().ToUpperInvariant();
            Name = (Name ?? string.Empty).Trim();
            Color = (Color ?? string.Empty).Trim().ToUpperInvariant();
            Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim();
            SpecialBreaks = (SpecialBreaks ?? new()).Where(b => b != null && !b.IsEmpty).ToList();
            foreach (var b in SpecialBreaks) b.Name = string.IsNullOrWhiteSpace(b.Name) ? null : b.Name.Trim();
        }
    }

    // ---- Interactive editor (JSON) ----

    public class SlotInput
    {
        public int LessonNo { get; set; }
        /// <summary>Minutes since midnight.</summary>
        public int Start { get; set; }
        public int End { get; set; }
        public bool Manual { get; set; }
    }

    public class ProgramInput
    {
        /// <summary>null = standard program; 1 = Monday ... 7 = Sunday = custom program of the day.</summary>
        public int? Day { get; set; }
        public List<SlotInput> Slots { get; set; } = new();
    }

    public class ShiftProgramsInput
    {
        public int Id { get; set; }
        public string? RowVersion { get; set; }
        /// <summary>Parameters of the standard program (minutes).</summary>
        public int StartMinute { get; set; }
        public int LessonMinutes { get; set; }
        public int BreakMinutes { get; set; }
        public int LessonCount { get; set; }
        public List<ShiftBreakInput> SpecialBreaks { get; set; } = new();
        /// <summary>The standard program and every custom day (a day not listed has no custom program).</summary>
        public List<ProgramInput> Programs { get; set; } = new();
    }

    public class ShiftProgramsSaveInput
    {
        public int SchoolYearId { get; set; }
        public List<ShiftProgramsInput> Shifts { get; set; } = new();
    }

    // ---- Default shift of the levels (JSON) ----

    public class LevelShiftRowInput
    {
        public int GradeLevelId { get; set; }
        public int? ShiftId { get; set; }
    }

    public class LevelShiftsSaveInput
    {
        public int SchoolYearId { get; set; }
        public List<LevelShiftRowInput> Rows { get; set; } = new();
        /// <summary>Also move the classes that follow the default shift of their level (custom shifts are kept).</summary>
        public bool UpdateInheritedClasses { get; set; } = true;
    }

    // ---- Copy from another year ----

    public class ShiftCopyInput
    {
        public int SourceYearId { get; set; }
        /// <summary>Source shifts to copy.</summary>
        public List<int> Selected { get; set; } = new();
        public bool CopyCustomDays { get; set; } = true;
        public bool CopyLevels { get; set; } = true;
        /// <summary>Shifts with the same code in the target year are replaced (needs <see cref="ConfirmOverwrite"/>).</summary>
        public bool Overwrite { get; set; }
        public bool ConfirmOverwrite { get; set; }
    }
}
