using System;
using System.Collections.Generic;
using System.Linq;
using DocumentPortal.Models.SchoolYears;

namespace DocumentPortal.Services.SchoolYears
{
    /// <summary>What a day is, after applying the priority rules (one kind per day, no double counting).</summary>
    public enum CalendarDayKind
    {
        /// <summary>Outside the administrative interval of the school year.</summary>
        OutsideYear,
        /// <summary>Regular timetable classes (inside a learning module, or any working day when no module is defined).</summary>
        Classes,
        /// <summary>Working day without classes: inside the year but outside every learning module.</summary>
        NoClasses,
        /// <summary>Day of the week that is not a working day (and no other rule applies).</summary>
        Weekend,
        Vacation,
        PublicHoliday,
        ClassSuspension,
        SchoolDifferent,
        GreenWeek,
        Exams,
        Simulations,
        OtherActivities,
        RecoveryDay
    }

    public enum WeekType { A, B }

    /// <summary>Minimal period data used by the calculations (no tracking, no navigation).</summary>
    public sealed record CalendarPeriodInfo(
        int Id,
        CalendarPeriodType Type,
        string Name,
        DateOnly StartDate,
        DateOnly EndDate,
        bool HasRegularClasses,
        byte? ActsAsDayOfWeek)
    {
        public bool Covers(DateOnly date) => StartDate <= date && date <= EndDate;
        public bool Overlaps(DateOnly start, DateOnly end) => StartDate <= end && start <= EndDate;
        public int Days => EndDate.DayNumber - StartDate.DayNumber + 1;
    }

    /// <summary>Weekly rules and interval of a school year.</summary>
    public sealed record SchoolYearRules(
        int Id,
        DateOnly StartDate,
        DateOnly EndDate,
        byte WorkingDaysMask,
        WeekMode WeekMode,
        DateOnly? WeekAReferenceDate);

    public sealed record CalendarDay(
        DateOnly Date,
        CalendarDayKind Kind,
        /// <summary>School activity takes place (classes, special activities, recovery days).</summary>
        bool IsActivityDay,
        /// <summary>The regular timetable applies.</summary>
        bool HasRegularTimetable,
        /// <summary>Weekday whose timetable applies (differs from the date's weekday on recovery days); null without regular timetable.</summary>
        DayOfWeek? EffectiveDayOfWeek,
        /// <summary>A/B week of the calendar week (also during vacations); null for single-week years.</summary>
        WeekType? WeekType,
        /// <summary>Period that decided the kind of the day, if any.</summary>
        CalendarPeriodInfo? DecidingPeriod,
        /// <summary>Every period covering the day.</summary>
        IReadOnlyList<CalendarPeriodInfo> Periods)
    {
        public bool IsInSchoolYear => Kind != CalendarDayKind.OutsideYear;
    }

    public sealed record CalendarSummary(
        int RegularTimetableDays,
        int TeachingWeeks,
        int VacationDays,
        int SpecialActivityDays,
        int RecoveryDays,
        int PublicHolidayDays,
        /// <summary>Days with regular timetable by effective weekday (index 0 = Monday ... 6 = Sunday), recovery days included.</summary>
        IReadOnlyList<int> RegularDaysByWeekday);

    /// <summary>
    /// Pure calculations of a school calendar. Days are computed from the year rules and the periods,
    /// never stored.
    ///
    /// Priority (first rule that applies wins):
    /// 1. outside the year interval → OutsideYear;
    /// 2. recovery day → classes with the timetable of ActsAsDayOfWeek;
    /// 3. public holiday → no activity;
    /// 4. class suspension → no activity;
    /// 5. special activity (Școala altfel, Săptămâna verde, exams, simulations, other) on a working day
    ///    → school activity, regular timetable only if the period says so;
    /// 6. vacation → no activity (weekends included);
    /// 7. non-working day of the week → weekend;
    /// 8. learning module → classes; when modules exist, a working day outside every module has no classes;
    ///    when no module is defined, every working day of the year has classes.
    /// Contradictory overlaps are rejected when periods are saved (see <see cref="ValidatePeriod"/>).
    /// </summary>
    public sealed class SchoolCalendar
    {
        private readonly IReadOnlyList<CalendarPeriodInfo> _periods;
        private readonly bool _hasModules;

        public SchoolCalendar(SchoolYearRules year, IEnumerable<CalendarPeriodInfo> periods)
        {
            Year = year;
            _periods = periods.OrderBy(p => p.StartDate).ThenBy(p => p.Type).ThenBy(p => p.Id).ToList();
            _hasModules = _periods.Any(p => p.Type == CalendarPeriodType.LearningModule);
        }

        public SchoolYearRules Year { get; }
        public IReadOnlyList<CalendarPeriodInfo> Periods => _periods;

        public static bool IsSpecialActivity(CalendarPeriodType type) => type is CalendarPeriodType.SchoolDifferent
            or CalendarPeriodType.GreenWeek or CalendarPeriodType.Exams or CalendarPeriodType.Simulations
            or CalendarPeriodType.OtherActivities;

        /// <summary>No school activity at all; regular classes are impossible.</summary>
        public static bool IsClosure(CalendarPeriodType type) => type is CalendarPeriodType.Vacation
            or CalendarPeriodType.PublicHoliday or CalendarPeriodType.ClassSuspension;

        /// <summary>Default of the "regular classes" flag for a new period of the given type.</summary>
        public static bool DefaultHasRegularClasses(CalendarPeriodType type) =>
            type is CalendarPeriodType.LearningModule or CalendarPeriodType.RecoveryDay;

        /// <summary>The flag is fixed by the type (modules, recoveries, closures) or chosen by the user (special activities).</summary>
        public static bool HasFixedRegularClasses(CalendarPeriodType type) => !IsSpecialActivity(type);

        /// <summary>A/B week of a date; weeks start on Monday and alternate regardless of vacations.</summary>
        public static WeekType? GetWeekType(SchoolYearRules year, DateOnly date)
        {
            if (year.WeekMode != WeekMode.AlternatingAB || year.WeekAReferenceDate == null) return null;
            var weeks = (MondayOf(date).DayNumber - MondayOf(year.WeekAReferenceDate.Value).DayNumber) / 7;
            return ((weeks % 2) + 2) % 2 == 0 ? WeekType.A : WeekType.B;
        }

        public static DateOnly MondayOf(DateOnly date) => date.AddDays(-WorkingDays.IsoIndex(date.DayOfWeek));

        public CalendarDay GetDay(DateOnly date)
        {
            var covering = _periods.Where(p => p.Covers(date)).ToList();
            var weekType = GetWeekType(Year, date);

            if (date < Year.StartDate || date > Year.EndDate)
            {
                return new CalendarDay(date, CalendarDayKind.OutsideYear, false, false, null, weekType, null, covering);
            }

            CalendarPeriodInfo? Find(Func<CalendarPeriodType, bool> match) => covering.FirstOrDefault(p => match(p.Type));
            CalendarDay NoActivity(CalendarDayKind kind, CalendarPeriodInfo? period) =>
                new(date, kind, false, false, null, weekType, period, covering);

            var recovery = Find(t => t == CalendarPeriodType.RecoveryDay);
            if (recovery != null)
            {
                var effective = WorkingDays.FromIsoNumber(recovery.ActsAsDayOfWeek ?? WorkingDays.IsoNumber(date.DayOfWeek));
                return new CalendarDay(date, CalendarDayKind.RecoveryDay, true, true, effective, weekType, recovery, covering);
            }

            var holiday = Find(t => t == CalendarPeriodType.PublicHoliday);
            if (holiday != null) return NoActivity(CalendarDayKind.PublicHoliday, holiday);

            var suspension = Find(t => t == CalendarPeriodType.ClassSuspension);
            if (suspension != null) return NoActivity(CalendarDayKind.ClassSuspension, suspension);

            var isWorkingDay = WorkingDays.Contains(Year.WorkingDaysMask, date.DayOfWeek);
            var special = isWorkingDay ? Find(IsSpecialActivity) : null;
            if (special != null)
            {
                return new CalendarDay(date, KindOf(special.Type), true, special.HasRegularClasses,
                    special.HasRegularClasses ? date.DayOfWeek : null, weekType, special, covering);
            }

            var vacation = Find(t => t == CalendarPeriodType.Vacation);
            if (vacation != null) return NoActivity(CalendarDayKind.Vacation, vacation);

            if (!isWorkingDay) return NoActivity(CalendarDayKind.Weekend, null);

            var module = Find(t => t == CalendarPeriodType.LearningModule);
            if (module != null || !_hasModules)
            {
                return new CalendarDay(date, CalendarDayKind.Classes, true, true, date.DayOfWeek, weekType, module, covering);
            }
            return NoActivity(CalendarDayKind.NoClasses, null);
        }

        public IEnumerable<CalendarDay> GetDays(DateOnly from, DateOnly to)
        {
            for (var d = from; d <= to; d = d.AddDays(1)) yield return GetDay(d);
        }

        /// <summary>Every day of the administrative interval.</summary>
        public IEnumerable<CalendarDay> GetDays() => GetDays(Year.StartDate, Year.EndDate);

        public CalendarSummary GetSummary()
        {
            var days = GetDays().ToList();
            var byWeekday = new int[7];
            foreach (var day in days.Where(d => d.HasRegularTimetable))
            {
                byWeekday[WorkingDays.IsoIndex(day.EffectiveDayOfWeek!.Value)]++;
            }

            return new CalendarSummary(
                RegularTimetableDays: days.Count(d => d.HasRegularTimetable),
                TeachingWeeks: days.Where(d => d.HasRegularTimetable).Select(d => MondayOf(d.Date)).Distinct().Count(),
                VacationDays: days.Count(d => d.Kind == CalendarDayKind.Vacation),
                SpecialActivityDays: days.Count(d => d.DecidingPeriod != null && IsSpecialActivity(d.DecidingPeriod.Type)),
                RecoveryDays: days.Count(d => d.Kind == CalendarDayKind.RecoveryDay),
                PublicHolidayDays: days.Count(d => d.Kind == CalendarDayKind.PublicHoliday),
                RegularDaysByWeekday: byWeekday);
        }

        public static CalendarDayKind KindOf(CalendarPeriodType type) => type switch
        {
            CalendarPeriodType.LearningModule => CalendarDayKind.Classes,
            CalendarPeriodType.Vacation => CalendarDayKind.Vacation,
            CalendarPeriodType.PublicHoliday => CalendarDayKind.PublicHoliday,
            CalendarPeriodType.SchoolDifferent => CalendarDayKind.SchoolDifferent,
            CalendarPeriodType.GreenWeek => CalendarDayKind.GreenWeek,
            CalendarPeriodType.Exams => CalendarDayKind.Exams,
            CalendarPeriodType.Simulations => CalendarDayKind.Simulations,
            CalendarPeriodType.RecoveryDay => CalendarDayKind.RecoveryDay,
            CalendarPeriodType.OtherActivities => CalendarDayKind.OtherActivities,
            CalendarPeriodType.ClassSuspension => CalendarDayKind.ClassSuspension,
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };

        /// <summary>
        /// Checks a new or changed period against the year and the other periods. Returns a localization
        /// key with the field it belongs to, or null when the period is valid.
        ///
        /// Allowed overlaps: holidays, suspensions, special activities and recovery days inside modules;
        /// holidays and suspensions inside vacations or special activities; special activities without
        /// regular classes and recovery days inside vacations.
        /// Rejected (contradictory or ambiguous): two periods of the same type; a module and a vacation;
        /// two different special activities; a recovery day on a public holiday, a suspension or a special
        /// activity; a special activity with regular classes inside a vacation.
        /// </summary>
        public static (string MessageKey, string? Field)? ValidatePeriod(
            SchoolYearRules year, CalendarPeriodInfo candidate, IEnumerable<CalendarPeriodInfo> others)
        {
            if (candidate.EndDate < candidate.StartDate)
                return ("The end date must not be before the start date.", "EndDate");
            if (candidate.StartDate < year.StartDate || candidate.EndDate > year.EndDate)
                return ("The period must be inside the school year.", "StartDate");

            if (candidate.Type == CalendarPeriodType.RecoveryDay)
            {
                if (candidate.StartDate != candidate.EndDate)
                    return ("A recovery day must be a single day.", "EndDate");
                if (candidate.ActsAsDayOfWeek is not (>= 1 and <= 7))
                    return ("Choose the day of the week whose timetable is followed.", "ActsAsDayOfWeek");
                if (!WorkingDays.Contains(year.WorkingDaysMask, WorkingDays.FromIsoNumber(candidate.ActsAsDayOfWeek.Value)))
                    return ("The recovered day of the week must be a working day of the school year.", "ActsAsDayOfWeek");
            }
            else if (candidate.ActsAsDayOfWeek != null)
            {
                return ("Only recovery days follow the timetable of another day.", "ActsAsDayOfWeek");
            }

            if (IsClosure(candidate.Type) && candidate.HasRegularClasses)
                return ("This type of period cannot have regular classes.", "HasRegularClasses");
            if ((candidate.Type is CalendarPeriodType.LearningModule or CalendarPeriodType.RecoveryDay) && !candidate.HasRegularClasses)
                return ("This type of period always has regular classes.", "HasRegularClasses");

            foreach (var other in others.Where(o => o.Id != candidate.Id && o.Overlaps(candidate.StartDate, candidate.EndDate)))
            {
                var conflict = Conflict(candidate, other) ?? Conflict(other, candidate);
                if (conflict != null) return (conflict, "StartDate");
            }
            return null;
        }

        private static string? Conflict(CalendarPeriodInfo a, CalendarPeriodInfo b)
        {
            if (a.Type == b.Type) return "The period overlaps another period of the same type.";
            if (a.Type == CalendarPeriodType.LearningModule && b.Type == CalendarPeriodType.Vacation)
                return "A learning module cannot overlap a vacation.";
            if (IsSpecialActivity(a.Type) && IsSpecialActivity(b.Type))
                return "Special activities cannot overlap each other.";
            if (a.Type == CalendarPeriodType.RecoveryDay
                && (b.Type is CalendarPeriodType.PublicHoliday or CalendarPeriodType.ClassSuspension || IsSpecialActivity(b.Type)))
                return "A recovery day cannot fall on a public holiday, a class suspension or a special activity.";
            if (IsSpecialActivity(a.Type) && a.HasRegularClasses && b.Type == CalendarPeriodType.Vacation)
                return "A special activity with regular classes cannot overlap a vacation.";
            return null;
        }
    }
}
