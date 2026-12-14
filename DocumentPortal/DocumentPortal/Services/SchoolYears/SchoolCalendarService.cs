using System;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.SchoolYears;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.SchoolYears
{
    /// <summary>
    /// Reusable calendar calculations for the active institution (timetable, generator, reports):
    /// for any date, whether it is a school activity day, whether the regular timetable applies, the
    /// kind of activity, the weekday whose timetable applies, the A/B week and the periods involved.
    /// Days are computed from the year and its periods; nothing is stored per day.
    /// </summary>
    public interface ISchoolCalendarService
    {
        /// <summary>Calendar of a year of the active institution; null if it does not exist there.</summary>
        Task<SchoolCalendar?> GetCalendarAsync(int schoolYearId);

        /// <summary>A day of a year of the active institution; null if the year does not exist there.</summary>
        Task<CalendarDay?> GetDayAsync(int schoolYearId, DateOnly date);

        /// <summary>A day in the school year of the active institution that contains the date; null if none does.</summary>
        Task<CalendarDay?> GetDayAsync(DateOnly date);
    }

    public class SchoolCalendarService : ISchoolCalendarService
    {
        private readonly ApplicationDbContext _db;

        public SchoolCalendarService(ApplicationDbContext db) => _db = db;

        public async Task<SchoolCalendar?> GetCalendarAsync(int schoolYearId)
        {
            // Both queries go through the institution filter.
            var year = await _db.SchoolYears.AsNoTracking().FirstOrDefaultAsync(y => y.Id == schoolYearId);
            if (year == null) return null;

            var periods = await _db.CalendarPeriods.AsNoTracking()
                .Where(p => p.SchoolYearId == schoolYearId)
                .Select(p => new CalendarPeriodInfo(p.Id, p.Type, p.Name, p.StartDate, p.EndDate, p.HasRegularClasses, p.ActsAsDayOfWeek))
                .ToListAsync();
            return new SchoolCalendar(RulesOf(year), periods);
        }

        public async Task<CalendarDay?> GetDayAsync(int schoolYearId, DateOnly date) =>
            (await GetCalendarAsync(schoolYearId))?.GetDay(date);

        public async Task<CalendarDay?> GetDayAsync(DateOnly date)
        {
            var yearId = await _db.SchoolYears.AsNoTracking()
                .Where(y => y.StartDate <= date && date <= y.EndDate)
                .Select(y => (int?)y.Id)
                .FirstOrDefaultAsync();
            return yearId == null ? null : await GetDayAsync(yearId.Value, date);
        }

        public static SchoolYearRules RulesOf(SchoolYear year) =>
            new(year.Id, year.StartDate, year.EndDate, year.WorkingDaysMask, year.WeekMode, year.WeekAReferenceDate);
    }
}
