using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Services.SchoolYears;

namespace DocumentPortal.Tests
{
    /// <summary>Pure calendar calculations (no database).</summary>
    public class SchoolCalendarTests
    {
        private static DateOnly D(int y, int m, int d) => new(y, m, d);

        private static readonly SchoolYearRules Year = new(1, D(2026, 9, 1), D(2027, 8, 31), SchoolYear.DefaultWorkingDays,
            WeekMode.AlternatingAB, D(2026, 9, 7));

        private static int _id;
        private static CalendarPeriodInfo P(CalendarPeriodType type, DateOnly start, DateOnly end, bool? classes = null, byte? actsAs = null) =>
            new(Interlocked.Increment(ref _id), type, type.ToString(), start, end,
                classes ?? SchoolCalendar.DefaultHasRegularClasses(type), actsAs);

        /// <summary>Two modules with a vacation between them, holidays, Școala altfel and a recovery Saturday.</summary>
        private static SchoolCalendar Sample() => new(Year, new[]
        {
            P(CalendarPeriodType.LearningModule, D(2026, 9, 8), D(2026, 10, 23)),
            P(CalendarPeriodType.Vacation, D(2026, 10, 24), D(2026, 11, 1)),
            P(CalendarPeriodType.LearningModule, D(2026, 11, 2), D(2026, 12, 19)),
            P(CalendarPeriodType.SchoolDifferent, D(2026, 11, 16), D(2026, 11, 20)),
            P(CalendarPeriodType.PublicHoliday, D(2026, 11, 30), D(2026, 12, 1)),
            // Overlaps the holiday: the day is counted once.
            P(CalendarPeriodType.ClassSuspension, D(2026, 12, 1), D(2026, 12, 1)),
            P(CalendarPeriodType.RecoveryDay, D(2026, 12, 5), D(2026, 12, 5), actsAs: 5)
        });

        [Fact]
        public void Days_inside_modules_have_regular_classes_and_days_outside_modules_do_not()
        {
            var calendar = Sample();

            var monday = calendar.GetDay(D(2026, 9, 7)); // working day of the year, before the first module
            Assert.Equal(CalendarDayKind.NoClasses, monday.Kind);
            Assert.False(monday.HasRegularTimetable);

            var tuesday = calendar.GetDay(D(2026, 9, 8));
            Assert.Equal(CalendarDayKind.Classes, tuesday.Kind);
            Assert.True(tuesday.IsActivityDay);
            Assert.True(tuesday.HasRegularTimetable);
            Assert.Equal(DayOfWeek.Tuesday, tuesday.EffectiveDayOfWeek);

            Assert.Equal(CalendarDayKind.Weekend, calendar.GetDay(D(2026, 9, 12)).Kind);
            Assert.Equal(CalendarDayKind.OutsideYear, calendar.GetDay(D(2026, 8, 31)).Kind);
            // After the last module, still inside the administrative interval.
            Assert.Equal(CalendarDayKind.NoClasses, calendar.GetDay(D(2027, 6, 1)).Kind);
        }

        [Fact]
        public void Without_modules_every_working_day_of_the_year_has_classes()
        {
            var calendar = new SchoolCalendar(Year, new[] { P(CalendarPeriodType.Vacation, D(2026, 12, 21), D(2027, 1, 6)) });
            Assert.True(calendar.GetDay(D(2026, 9, 1)).HasRegularTimetable);
            Assert.False(calendar.GetDay(D(2026, 12, 22)).HasRegularTimetable);
            Assert.False(calendar.GetDay(D(2026, 9, 5)).HasRegularTimetable); // Saturday
        }

        [Fact]
        public void Exceptions_take_priority_over_the_regular_program()
        {
            var calendar = Sample();

            var vacationSaturday = calendar.GetDay(D(2026, 10, 24));
            Assert.Equal(CalendarDayKind.Vacation, vacationSaturday.Kind);
            Assert.False(vacationSaturday.IsActivityDay);

            var holiday = calendar.GetDay(D(2026, 12, 1)); // inside a module, holiday and suspension
            Assert.Equal(CalendarDayKind.PublicHoliday, holiday.Kind);
            Assert.False(holiday.IsActivityDay);
            Assert.Equal(3, holiday.Periods.Count);

            // Școala altfel: school activity without the regular timetable.
            var altfel = calendar.GetDay(D(2026, 11, 18));
            Assert.Equal(CalendarDayKind.SchoolDifferent, altfel.Kind);
            Assert.True(altfel.IsActivityDay);
            Assert.False(altfel.HasRegularTimetable);
            Assert.Null(altfel.EffectiveDayOfWeek);
        }

        [Fact]
        public void A_recovery_saturday_follows_the_timetable_of_the_recovered_day()
        {
            var day = Sample().GetDay(D(2026, 12, 5));
            Assert.Equal(DayOfWeek.Saturday, day.Date.DayOfWeek);
            Assert.Equal(CalendarDayKind.RecoveryDay, day.Kind);
            Assert.True(day.HasRegularTimetable);
            Assert.Equal(DayOfWeek.Friday, day.EffectiveDayOfWeek);
        }

        [Fact]
        public void Weeks_alternate_by_the_calendar_including_vacations()
        {
            var calendar = Sample();
            Assert.Equal(WeekType.A, calendar.GetDay(D(2026, 9, 7)).WeekType);
            Assert.Equal(WeekType.A, calendar.GetDay(D(2026, 9, 13)).WeekType);  // Sunday of the same week
            Assert.Equal(WeekType.B, calendar.GetDay(D(2026, 9, 14)).WeekType);
            Assert.Equal(WeekType.B, calendar.GetDay(D(2026, 9, 1)).WeekType);   // week before the reference
            Assert.Equal(WeekType.B, calendar.GetDay(D(2026, 10, 26)).WeekType); // vacation week, 7 weeks later
            Assert.Equal(WeekType.A, calendar.GetDay(D(2026, 11, 2)).WeekType);  // the alternation went on during the vacation

            var single = new SchoolCalendar(Year with { WeekMode = WeekMode.Single, WeekAReferenceDate = null }, Array.Empty<CalendarPeriodInfo>());
            Assert.Null(single.GetDay(D(2026, 9, 7)).WeekType);
        }

        [Fact]
        public void Summary_counts_each_day_once()
        {
            var summary = Sample().GetSummary();

            // Module 1: 34 days. Module 2: 35 - 5 (Școala altfel) - 2 (holidays) + 1 (recovery) = 29.
            Assert.Equal(63, summary.RegularTimetableDays);
            Assert.Equal(13, summary.TeachingWeeks); // the Școala altfel week has no regular classes
            Assert.Equal(9, summary.VacationDays);
            Assert.Equal(5, summary.SpecialActivityDays);
            Assert.Equal(1, summary.RecoveryDays);
            Assert.Equal(2, summary.PublicHolidayDays); // 1 December is a holiday and a suspension: counted once

            // Fridays: 7 + 6 + the recovery Saturday; Tuesdays: 7 + 6 - 1 December.
            Assert.Equal(14, summary.RegularDaysByWeekday[4]);
            Assert.Equal(12, summary.RegularDaysByWeekday[1]);
            Assert.Equal(0, summary.RegularDaysByWeekday[5]);
            Assert.Equal(summary.RegularTimetableDays, summary.RegularDaysByWeekday.Sum());
        }

        [Theory]
        [InlineData(CalendarPeriodType.Vacation, "2026-10-20", "2026-10-25", null, "A learning module cannot overlap a vacation.")]
        [InlineData(CalendarPeriodType.LearningModule, "2026-10-01", "2026-10-02", null, "The period overlaps another period of the same type.")]
        [InlineData(CalendarPeriodType.GreenWeek, "2026-11-19", "2026-11-25", null, "Special activities cannot overlap each other.")]
        [InlineData(CalendarPeriodType.Exams, "2026-10-26", "2026-10-27", true, "A special activity with regular classes cannot overlap a vacation.")]
        [InlineData(CalendarPeriodType.LearningModule, "2027-08-30", "2027-09-02", null, "The period must be inside the school year.")]
        public void Contradictory_periods_are_rejected(CalendarPeriodType type, string start, string end, bool? classes, string expected)
        {
            var calendar = Sample();
            var candidate = P(type, DateOnly.Parse(start), DateOnly.Parse(end), classes);
            var error = SchoolCalendar.ValidatePeriod(Year, candidate, calendar.Periods);
            Assert.Equal(expected, error?.MessageKey);
        }

        [Fact]
        public void Recovery_days_are_single_working_days_outside_closures()
        {
            var periods = Sample().Periods;
            string? Check(CalendarPeriodInfo p) => SchoolCalendar.ValidatePeriod(Year, p, periods)?.MessageKey;

            Assert.Null(Check(P(CalendarPeriodType.RecoveryDay, D(2026, 12, 12), D(2026, 12, 12), actsAs: 1)));
            Assert.Equal("A recovery day must be a single day.",
                Check(P(CalendarPeriodType.RecoveryDay, D(2026, 12, 12), D(2026, 12, 13), actsAs: 1)));
            Assert.Equal("The recovered day of the week must be a working day of the school year.",
                Check(P(CalendarPeriodType.RecoveryDay, D(2026, 12, 12), D(2026, 12, 12), actsAs: 6)));
            Assert.Equal("A recovery day cannot fall on a public holiday, a class suspension or a special activity.",
                Check(P(CalendarPeriodType.RecoveryDay, D(2026, 11, 30), D(2026, 11, 30), actsAs: 1)));
            Assert.Equal("Choose the day of the week whose timetable is followed.",
                Check(P(CalendarPeriodType.RecoveryDay, D(2026, 12, 12), D(2026, 12, 12))));
        }

        [Fact]
        public void Justified_overlaps_are_allowed()
        {
            var periods = Sample().Periods;
            string? Check(CalendarPeriodInfo p) => SchoolCalendar.ValidatePeriod(Year, p, periods)?.MessageKey;

            Assert.Null(Check(P(CalendarPeriodType.PublicHoliday, D(2026, 10, 2), D(2026, 10, 2))));          // inside a module
            Assert.Null(Check(P(CalendarPeriodType.PublicHoliday, D(2026, 10, 28), D(2026, 10, 28))));        // inside a vacation
            Assert.Null(Check(P(CalendarPeriodType.Exams, D(2026, 10, 26), D(2026, 10, 27), classes: false))); // exams in a vacation
            Assert.Null(Check(P(CalendarPeriodType.ClassSuspension, D(2026, 9, 21), D(2026, 9, 25))));        // inside a module
            Assert.Equal("This type of period cannot have regular classes.",
                Check(P(CalendarPeriodType.Vacation, D(2027, 2, 1), D(2027, 2, 7), classes: true)));
        }

        [Fact]
        public void Special_activity_with_regular_classes_keeps_the_timetable()
        {
            var calendar = new SchoolCalendar(Year, new[]
            {
                P(CalendarPeriodType.LearningModule, D(2026, 9, 8), D(2026, 10, 23)),
                P(CalendarPeriodType.Simulations, D(2026, 10, 5), D(2026, 10, 6), classes: true)
            });
            var day = calendar.GetDay(D(2026, 10, 5));
            Assert.Equal(CalendarDayKind.Simulations, day.Kind);
            Assert.True(day.HasRegularTimetable);
            Assert.Equal(DayOfWeek.Monday, day.EffectiveDayOfWeek);
            Assert.Equal(2, calendar.GetSummary().SpecialActivityDays);
        }
    }
}
