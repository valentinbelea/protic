using System;
using System.Collections.Generic;
using System.Globalization;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Services.SchoolYears;

namespace DocumentPortal.ViewModels.SchoolYears
{
    /// <summary>Formatting helpers for the school year and calendar views (current UI culture).</summary>
    public static class CalendarDisplay
    {
        private static DateTimeFormatInfo Format => CultureInfo.CurrentCulture.DateTimeFormat;

        public static string Capitalize(string value) =>
            string.IsNullOrEmpty(value) ? value : char.ToUpper(value[0], CultureInfo.CurrentCulture) + value[1..];

        public static string DayName(DayOfWeek day) => Capitalize(Format.GetDayName(day));

        /// <summary>Day name as written inside a sentence ("vineri" in Romanian, "Friday" in English).</summary>
        public static string DayNameInText(DayOfWeek day) => Format.GetDayName(day);

        /// <summary>Two letters (Lu, Ma, Mi...) for the calendar header and the working day toggles.</summary>
        public static string ShortDayName(DayOfWeek day)
        {
            var name = Format.GetAbbreviatedDayName(day).TrimEnd('.');
            return Capitalize(name.Length > 2 ? name[..2] : name);
        }

        public static string MonthTitle(int year, int month) =>
            $"{Capitalize(Format.GetMonthName(month))} {year}";

        public static string Date(DateOnly date) => date.ToString("d", CultureInfo.CurrentCulture);

        public static string LongDate(DateOnly date) =>
            Capitalize(date.ToString("dddd, d MMMM yyyy", CultureInfo.CurrentCulture));

        public static string Range(DateOnly start, DateOnly end) =>
            start == end ? Date(start) : $"{Date(start)} – {Date(end)}";

        public static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <summary>CSS modifier of a day kind or period type (sc-day--classes, sc-kind--vacation...).</summary>
        public static string Css(CalendarDayKind kind) => kind switch
        {
            CalendarDayKind.OutsideYear => "outside",
            CalendarDayKind.Classes => "classes",
            CalendarDayKind.NoClasses => "noclasses",
            CalendarDayKind.Weekend => "weekend",
            CalendarDayKind.Vacation => "vacation",
            CalendarDayKind.PublicHoliday => "holiday",
            CalendarDayKind.ClassSuspension => "suspension",
            CalendarDayKind.SchoolDifferent => "school-different",
            CalendarDayKind.GreenWeek => "green-week",
            CalendarDayKind.Exams => "exams",
            CalendarDayKind.Simulations => "exams",
            CalendarDayKind.OtherActivities => "other",
            CalendarDayKind.RecoveryDay => "recovery",
            _ => "classes"
        };

        public static string Css(CalendarPeriodType type) => Css(SchoolCalendar.KindOf(type));

        /// <summary>Localization keys.</summary>
        public static string Key(CalendarPeriodType type) => "PeriodType." + type;
        public static string Key(CalendarDayKind kind) => "DayKind." + kind;
        public static string Key(SchoolYearStatus status) => "YearStatus." + status;
        public static string Key(WeekMode mode) => "WeekMode." + mode;

        public static readonly IReadOnlyList<CalendarPeriodType> PeriodTypes = new[]
        {
            CalendarPeriodType.LearningModule, CalendarPeriodType.Vacation, CalendarPeriodType.PublicHoliday,
            CalendarPeriodType.SchoolDifferent, CalendarPeriodType.GreenWeek, CalendarPeriodType.Exams,
            CalendarPeriodType.Simulations, CalendarPeriodType.RecoveryDay, CalendarPeriodType.OtherActivities,
            CalendarPeriodType.ClassSuspension
        };

        /// <summary>Legend entries, in display order (exams and simulations share a color).</summary>
        public static readonly IReadOnlyList<CalendarDayKind> LegendKinds = new[]
        {
            CalendarDayKind.Classes, CalendarDayKind.PublicHoliday, CalendarDayKind.Vacation,
            CalendarDayKind.SchoolDifferent, CalendarDayKind.GreenWeek, CalendarDayKind.Exams,
            CalendarDayKind.RecoveryDay, CalendarDayKind.OtherActivities, CalendarDayKind.ClassSuspension,
            CalendarDayKind.NoClasses, CalendarDayKind.Weekend
        };

        /// <summary>Months of the year interval, starting with the first month of the school year.</summary>
        public static IEnumerable<(int Year, int Month)> Months(DateOnly start, DateOnly end)
        {
            for (var m = new DateOnly(start.Year, start.Month, 1); m <= end; m = m.AddMonths(1))
                yield return (m.Year, m.Month);
        }
    }
}
