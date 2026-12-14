using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using DocumentPortal.Data.Configurations.SchoolYears;
using DocumentPortal.Models.SchoolYears;

namespace DocumentPortal.ViewModels.SchoolYears
{
    public class SchoolYearInput
    {
        [Display(Name = "Name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(SchoolYearConfiguration.NameMaxLength, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Name { get; set; } = string.Empty;

        [Display(Name = "Start date")]
        [Required(ErrorMessage = "The {0} field is required.")]
        public DateOnly? StartDate { get; set; }

        [Display(Name = "End date")]
        [Required(ErrorMessage = "The {0} field is required.")]
        public DateOnly? EndDate { get; set; }

        /// <summary>Working days, 1 = Monday ... 7 = Sunday.</summary>
        [Display(Name = "Working days")]
        public List<int> WorkingDays { get; set; } = new() { 1, 2, 3, 4, 5 };

        [Display(Name = "Week type")]
        public WeekMode WeekMode { get; set; } = WeekMode.Single;

        [Display(Name = "Reference Monday of a week A")]
        public DateOnly? WeekAReferenceDate { get; set; }

        public void Normalize()
        {
            Name = (Name ?? string.Empty).Trim();
            WorkingDays = (WorkingDays ?? new List<int>()).Where(d => d is >= 1 and <= 7).Distinct().OrderBy(d => d).ToList();
            if (WeekMode != WeekMode.AlternatingAB) WeekAReferenceDate = null;
        }

        public byte WorkingDaysMask() =>
            (byte)WorkingDays.Aggregate(0, (mask, d) => mask | (1 << (d - 1)));

        public static List<int> FromMask(byte mask) =>
            Enumerable.Range(1, 7).Where(d => (mask & (1 << (d - 1))) != 0).ToList();

        /// <summary>"2026–2027" for a year starting in 2026 and ending in 2027.</summary>
        public static string ProposeName(DateOnly start, DateOnly end) =>
            start.Year == end.Year ? start.Year.ToString() : $"{start.Year}–{end.Year}";
    }

    public class CalendarPeriodInput
    {
        [Display(Name = "Period type")]
        [Required(ErrorMessage = "The {0} field is required.")]
        public CalendarPeriodType? Type { get; set; }

        [Display(Name = "Name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(CalendarPeriodConfiguration.NameMaxLength, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Name { get; set; } = string.Empty;

        [Display(Name = "Start date")]
        [Required(ErrorMessage = "The {0} field is required.")]
        public DateOnly? StartDate { get; set; }

        [Display(Name = "End date")]
        [Required(ErrorMessage = "The {0} field is required.")]
        public DateOnly? EndDate { get; set; }

        [Display(Name = "Regular timetable classes are held")]
        public bool HasRegularClasses { get; set; }

        /// <summary>Recovery days: 1 = Monday ... 7 = Sunday.</summary>
        [Display(Name = "Follows the timetable of")]
        public int? ActsAsDayOfWeek { get; set; }

        [Display(Name = "Notes")]
        [StringLength(CalendarPeriodConfiguration.NotesMaxLength, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? Notes { get; set; }

        public void Normalize()
        {
            Name = (Name ?? string.Empty).Trim();
            Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim();
            if (Type is { } type)
            {
                if (Services.SchoolYears.SchoolCalendar.HasFixedRegularClasses(type))
                    HasRegularClasses = Services.SchoolYears.SchoolCalendar.DefaultHasRegularClasses(type);
                if (type != CalendarPeriodType.RecoveryDay) ActsAsDayOfWeek = null;
                else if (StartDate != null) EndDate = StartDate;
            }
        }
    }
}
