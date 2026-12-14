using System;
using DocumentPortal.Models.Institutions;

namespace DocumentPortal.Models.SchoolYears
{
    public enum CalendarPeriodType : byte
    {
        LearningModule = 1,
        Vacation = 2,
        PublicHoliday = 3,
        SchoolDifferent = 4,
        GreenWeek = 5,
        Exams = 6,
        Simulations = 7,
        RecoveryDay = 8,
        OtherActivities = 9,
        ClassSuspension = 10
    }

    /// <summary>
    /// Period of the school calendar (module, vacation, holiday, special activity, recovery day...).
    /// Applies to the whole institution. The calendar is computed from these rows; days are not stored.
    /// </summary>
    public class CalendarPeriod : IInstitutionScoped
    {
        public int Id { get; set; }
        /// <summary>Copy of the year's institution (composite FK), used by the institution filter.</summary>
        public int InstitutionId { get; set; }
        public int SchoolYearId { get; set; }
        public CalendarPeriodType Type { get; set; }
        public string Name { get; set; } = string.Empty;
        public DateOnly StartDate { get; set; }
        public DateOnly EndDate { get; set; }
        /// <summary>Regular timetable classes are held during the period.</summary>
        public bool HasRegularClasses { get; set; }
        /// <summary>Recovery days: weekday whose timetable is followed (1 = Monday ... 7 = Sunday).</summary>
        public byte? ActsAsDayOfWeek { get; set; }
        public string? Notes { get; set; }

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public SchoolYear? SchoolYear { get; set; }
    }
}
