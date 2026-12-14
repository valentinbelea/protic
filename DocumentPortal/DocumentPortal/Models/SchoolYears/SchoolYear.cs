using System;
using System.Collections.Generic;
using DocumentPortal.Models.Institutions;

namespace DocumentPortal.Models.SchoolYears
{
    public enum SchoolYearStatus : byte
    {
        /// <summary>Being configured.</summary>
        Draft = 0,
        Active = 1,
        /// <summary>Read only; cannot be the current year.</summary>
        Closed = 2
    }

    public enum WeekMode : byte
    {
        /// <summary>Every week has the same timetable.</summary>
        Single = 0,
        /// <summary>Alternating A/B weeks, computed from a reference Monday of a week A.</summary>
        AlternatingAB = 1
    }

    /// <summary>School year of an institution (administrative interval and weekly rules).</summary>
    public class SchoolYear : IInstitutionScoped
    {
        /// <summary>Monday..Friday (bit 0 = Monday ... bit 6 = Sunday).</summary>
        public const byte DefaultWorkingDays = 0b0011111;

        public int Id { get; set; }
        public int InstitutionId { get; set; }
        public string Name { get; set; } = string.Empty;
        public DateOnly StartDate { get; set; }
        public DateOnly EndDate { get; set; }
        /// <summary>At most one current year per institution (filtered unique index).</summary>
        public bool IsCurrent { get; set; }
        public byte WorkingDaysMask { get; set; } = DefaultWorkingDays;
        public WeekMode WeekMode { get; set; }
        /// <summary>A Monday of a week A; required for <see cref="WeekMode.AlternatingAB"/>.</summary>
        public DateOnly? WeekAReferenceDate { get; set; }
        public SchoolYearStatus Status { get; set; }
        /// <summary>Year whose configuration this one was copied from (same institution). Copying itself is not implemented yet.</summary>
        public int? CopiedFromSchoolYearId { get; set; }

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public Institution? Institution { get; set; }
        public SchoolYear? CopiedFromSchoolYear { get; set; }
        public ICollection<CalendarPeriod> Periods { get; set; } = new List<CalendarPeriod>();
    }

    public static class WorkingDays
    {
        /// <summary>Bit of a day of the week in <see cref="SchoolYear.WorkingDaysMask"/> (Monday = bit 0).</summary>
        public static byte Bit(DayOfWeek day) => (byte)(1 << IsoIndex(day));

        public static bool Contains(byte mask, DayOfWeek day) => (mask & Bit(day)) != 0;

        /// <summary>0 = Monday ... 6 = Sunday.</summary>
        public static int IsoIndex(DayOfWeek day) => ((int)day + 6) % 7;

        public static DayOfWeek FromIsoNumber(int isoNumber) => (DayOfWeek)(isoNumber % 7);

        /// <summary>1 = Monday ... 7 = Sunday.</summary>
        public static int IsoNumber(DayOfWeek day) => IsoIndex(day) + 1;

        /// <summary>Monday..Sunday.</summary>
        public static readonly DayOfWeek[] Week =
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
            DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
        };
    }
}
