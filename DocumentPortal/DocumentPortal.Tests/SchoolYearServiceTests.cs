using DocumentPortal.Models;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Services;
using DocumentPortal.Services.SchoolYears;
using DocumentPortal.ViewModels.SchoolYears;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Tests
{
    [Collection(DatabaseCollection.Name)]
    public class SchoolYearServiceTests
    {
        private readonly TestDatabase _db;
        public SchoolYearServiceTests(TestDatabase db) => _db = db;

        private static DateOnly D(int y, int m, int d) => new(y, m, d);

        private static SchoolYearInput Year(int startYear, WeekMode mode = WeekMode.Single) => new()
        {
            Name = $"{startYear}–{startYear + 1}",
            StartDate = D(startYear, 9, 1),
            EndDate = D(startYear + 1, 8, 31),
            WeekMode = mode,
            WeekAReferenceDate = mode == WeekMode.AlternatingAB ? D(startYear, 9, 7) : null
        };

        private static CalendarPeriodInput Period(CalendarPeriodType type, DateOnly start, DateOnly end, int? actsAs = null) => new()
        {
            Type = type,
            Name = type.ToString(),
            StartDate = start,
            EndDate = end,
            HasRegularClasses = SchoolCalendar.DefaultHasRegularClasses(type),
            ActsAsDayOfWeek = actsAs
        };

        /// <summary>An institution (created by the platform administrator) with one user per role.</summary>
        private sealed record School(int InstitutionId, User Admin, User Manager, User Director, User Teacher);

        private async Task<School> SchoolAsync(ServiceProvider sp)
        {
            var platformAdmin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            var admin = await _db.CreateUserAsync(TestData.Unique("admin"));
            var manager = await _db.CreateUserAsync(TestData.Unique("manager"));
            var director = await _db.CreateUserAsync(TestData.Unique("director"));
            var teacher = await _db.CreateUserAsync(TestData.Unique("teacher"));

            await using var scope = await UserScope.CreateAsync(sp, platformAdmin);
            var created = await scope.Institutions.CreateAsync(TestData.Institution());
            Assert.True(created.Succeeded, created.MessageKey);
            var id = created.Value;
            foreach (var (user, role) in new[]
                     {
                         (admin, InstitutionRoleCodes.InstitutionAdmin), (manager, InstitutionRoleCodes.TimetableManager),
                         (director, InstitutionRoleCodes.Director), (teacher, InstitutionRoleCodes.Teacher)
                     })
            {
                var added = await scope.Members.AddMemberAsync(id, user.Username, new[] { role });
                Assert.True(added.Succeeded, added.MessageKey);
            }
            return new School(id, admin, manager, director, teacher);
        }

        private static async Task<int> CreateYearAsync(ServiceProvider sp, School school, SchoolYearInput input)
        {
            await using var scope = await UserScope.CreateAsync(sp, school.Manager, school.InstitutionId);
            var result = await scope.Years.CreateAsync(input);
            Assert.True(result.Succeeded, result.MessageKey);
            return result.Value;
        }

        [Fact]
        public async Task One_current_year_per_institution()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var first = await CreateYearAsync(sp, school, Year(2025));
            var second = await CreateYearAsync(sp, school, Year(2026));

            await using (var scope = await UserScope.CreateAsync(sp, school.Manager, school.InstitutionId))
            {
                Assert.True((await scope.Years.SetCurrentAsync(first)).Succeeded);
                Assert.True((await scope.Years.SetCurrentAsync(second)).Succeeded);
                var years = (await scope.Years.ListAsync()).Value!;
                Assert.Equal(second, years.Single(y => y.IsCurrent).Id);
            }

            // The filtered unique index guards the rule in the database too.
            await using var db = _db.CreateContext();
            var rows = await db.SchoolYears.IgnoreQueryFilters().Where(y => y.InstitutionId == school.InstitutionId).ToListAsync();
            foreach (var row in rows) row.IsCurrent = true;
            using (db.BeginPlatformScope())
            {
                await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            }
        }

        [Fact]
        public async Task Concurrent_changes_of_the_current_year_leave_exactly_one()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var ids = new List<int>();
            foreach (var y in new[] { 2023, 2024, 2025, 2026 }) ids.Add(await CreateYearAsync(sp, school, Year(y)));

            var results = await Task.WhenAll(ids.Select(async id =>
            {
                await using var scope = await UserScope.CreateAsync(sp, school.Manager, school.InstitutionId);
                return await scope.Years.SetCurrentAsync(id);
            }));
            Assert.Contains(results, r => r.Succeeded);

            await using var db = _db.CreateContext();
            Assert.Equal(1, await db.SchoolYears.IgnoreQueryFilters().CountAsync(y => y.InstitutionId == school.InstitutionId && y.IsCurrent));
        }

        [Fact]
        public async Task Years_of_an_institution_cannot_overlap_or_share_a_name()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            await CreateYearAsync(sp, school, Year(2026));

            await using var scope = await UserScope.CreateAsync(sp, school.Manager, school.InstitutionId);
            var overlapping = Year(2027);
            overlapping.StartDate = D(2027, 8, 15);
            overlapping.EndDate = D(2028, 7, 31);
            Assert.Equal("The interval overlaps another school year of the institution.", (await scope.Years.CreateAsync(overlapping)).MessageKey);

            var sameName = Year(2028);
            sameName.Name = "2026–2027";
            Assert.Equal("Name", (await scope.Years.CreateAsync(sameName)).Field);

            var noDays = Year(2029);
            noDays.WorkingDays.Clear();
            Assert.Equal("WorkingDays", (await scope.Years.CreateAsync(noDays)).Field);

            var notMonday = Year(2030, WeekMode.AlternatingAB);
            notMonday.WeekAReferenceDate = D(2030, 9, 3);
            Assert.Equal("The reference date of week A must be a Monday.", (await scope.Years.CreateAsync(notMonday)).MessageKey);

            // Another institution may use the same interval and name.
            var other = await SchoolAsync(sp);
            await CreateYearAsync(sp, other, Year(2026));
        }

        [Fact]
        public async Task Institutions_do_not_see_or_change_each_other_years_and_periods()
        {
            var sp = _db.BuildServices();
            var a = await SchoolAsync(sp);
            var b = await SchoolAsync(sp);
            var yearA = await CreateYearAsync(sp, a, Year(2026));
            int periodA;
            await using (var scope = await UserScope.CreateAsync(sp, a.Manager, a.InstitutionId))
            {
                periodA = (await scope.Periods.CreateAsync(yearA, Period(CalendarPeriodType.LearningModule, D(2026, 9, 8), D(2026, 10, 23)))).Value;
            }

            await using var other = await UserScope.CreateAsync(sp, b.Admin, b.InstitutionId);
            Assert.Empty((await other.Years.ListAsync()).Value!);
            Assert.Equal(ServiceErrorKind.NotFound, (await other.Years.GetAsync(yearA)).ErrorKind);
            Assert.Equal(ServiceErrorKind.NotFound, (await other.Years.UpdateAsync(yearA, Year(2026), null)).ErrorKind);
            Assert.Equal(ServiceErrorKind.NotFound, (await other.Years.SetCurrentAsync(yearA)).ErrorKind);
            Assert.Equal(ServiceErrorKind.NotFound, (await other.Years.DeleteAsync(yearA)).ErrorKind);
            Assert.Equal(ServiceErrorKind.NotFound, (await other.Periods.GetAsync(periodA)).ErrorKind);
            Assert.Equal(ServiceErrorKind.NotFound, (await other.Periods.DeleteAsync(periodA)).ErrorKind);
            Assert.Equal(ServiceErrorKind.NotFound,
                (await other.Periods.CreateAsync(yearA, Period(CalendarPeriodType.Vacation, D(2026, 10, 24), D(2026, 11, 1)))).ErrorKind);
            Assert.Null(await other.Calendar.GetCalendarAsync(yearA));

            // A period can never point to a year of another institution (composite foreign key).
            await using var db = _db.CreateContext();
            db.CalendarPeriods.Add(new CalendarPeriod
            {
                InstitutionId = b.InstitutionId, SchoolYearId = yearA, Type = CalendarPeriodType.PublicHoliday,
                Name = "x", StartDate = D(2026, 12, 1), EndDate = D(2026, 12, 1), CreatedAt = DateTime.UtcNow
            });
            using (db.BeginPlatformScope())
            {
                await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            }
        }

        [Fact]
        public async Task Rights_follow_the_institution_roles()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var yearId = await CreateYearAsync(sp, school, Year(2026)); // the timetable manager can create

            await using (var teacher = await UserScope.CreateAsync(sp, school.Teacher, school.InstitutionId))
            {
                Assert.True((await teacher.Years.ListAsync()).Succeeded);
                Assert.True(teacher.Years.Permissions.CanView);
                Assert.Equal(ServiceErrorKind.Forbidden, (await teacher.Years.CreateAsync(Year(2027))).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden, (await teacher.Years.ActivateAsync(yearId)).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden,
                    (await teacher.Periods.CreateAsync(yearId, Period(CalendarPeriodType.Vacation, D(2026, 10, 24), D(2026, 11, 1)))).ErrorKind);
            }

            await using (var director = await UserScope.CreateAsync(sp, school.Director, school.InstitutionId))
            {
                Assert.Equal(ServiceErrorKind.Forbidden, (await director.Years.UpdateAsync(yearId, Year(2026), null)).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden, (await director.Years.SetCurrentAsync(yearId)).ErrorKind);
                Assert.True((await director.Years.ActivateAsync(yearId)).Succeeded);
                Assert.True((await director.Years.CloseAsync(yearId)).Succeeded);
                Assert.True((await director.Years.ReopenAsync(yearId)).Succeeded);
            }

            await using (var manager = await UserScope.CreateAsync(sp, school.Manager, school.InstitutionId))
            {
                Assert.Equal(ServiceErrorKind.Forbidden, (await manager.Years.CloseAsync(yearId)).ErrorKind);
                Assert.True((await manager.Years.SetCurrentAsync(yearId)).Succeeded);
            }

            await using (var admin = await UserScope.CreateAsync(sp, school.Admin, school.InstitutionId))
            {
                // The current year cannot be closed.
                Assert.Equal("The current school year cannot be closed. Make another year current first.",
                    (await admin.Years.CloseAsync(yearId)).MessageKey);
            }

            // Roles accumulate: a teacher who becomes director may also close years.
            await using (var admin = await UserScope.CreateAsync(sp, school.Admin, school.InstitutionId))
            {
                var membership = (await admin.Members.GetMembersAsync(school.InstitutionId)).Value!.Single(m => m.UserId == school.Teacher.Id);
                Assert.True((await admin.Members.UpdateRolesAsync(school.InstitutionId, membership.MembershipId,
                    new[] { InstitutionRoleCodes.Teacher, InstitutionRoleCodes.Director })).Succeeded);
            }
            await using (var teacher = await UserScope.CreateAsync(sp, school.Teacher, school.InstitutionId))
            {
                Assert.True(teacher.Years.Permissions.CanCloseOrReopen);
                Assert.False(teacher.Years.Permissions.CanManage);
            }
        }

        [Fact]
        public async Task Closed_year_is_read_only_and_cannot_be_current()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var yearId = await CreateYearAsync(sp, school, Year(2026));

            await using var admin = await UserScope.CreateAsync(sp, school.Admin, school.InstitutionId);
            var period = (await admin.Periods.CreateAsync(yearId, Period(CalendarPeriodType.LearningModule, D(2026, 9, 8), D(2026, 10, 23)))).Value;
            Assert.True((await admin.Years.ActivateAsync(yearId)).Succeeded);
            Assert.True((await admin.Years.CloseAsync(yearId)).Succeeded);

            Assert.Equal("A closed school year cannot be the current year.", (await admin.Years.SetCurrentAsync(yearId)).MessageKey);
            Assert.Equal("A closed school year cannot be changed.", (await admin.Years.UpdateAsync(yearId, Year(2026), null)).MessageKey);
            Assert.Equal("A closed school year cannot be changed.",
                (await admin.Periods.CreateAsync(yearId, Period(CalendarPeriodType.Vacation, D(2026, 10, 24), D(2026, 11, 1)))).MessageKey);
            Assert.Equal("A closed school year cannot be changed.", (await admin.Periods.DeleteAsync(period)).MessageKey);

            Assert.True((await admin.Years.ReopenAsync(yearId)).Succeeded);
            Assert.True((await admin.Periods.DeleteAsync(period)).Succeeded);
        }

        [Fact]
        public async Task Year_interval_must_keep_its_periods_and_years_with_data_are_not_deleted()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var yearId = await CreateYearAsync(sp, school, Year(2026));

            await using var scope = await UserScope.CreateAsync(sp, school.Manager, school.InstitutionId);
            Assert.True((await scope.Periods.CreateAsync(yearId, Period(CalendarPeriodType.LearningModule, D(2026, 9, 8), D(2026, 10, 23)))).Succeeded);
            Assert.True((await scope.Periods.CreateAsync(yearId, Period(CalendarPeriodType.RecoveryDay, D(2026, 10, 3), D(2026, 10, 3), actsAs: 5))).Succeeded);

            var shorter = Year(2026);
            shorter.StartDate = D(2026, 9, 15);
            Assert.Equal("Some calendar periods are outside the new interval. Change or delete them first.",
                (await scope.Years.UpdateAsync(yearId, shorter, null)).MessageKey);

            // The recovery day follows the Friday timetable: Friday must stay a working day.
            var noFriday = Year(2026);
            noFriday.WorkingDays = new List<int> { 1, 2, 3, 4 };
            Assert.Equal("WorkingDays", (await scope.Years.UpdateAsync(yearId, noFriday, null)).Field);

            Assert.Equal("The school year has associated data and cannot be deleted.", (await scope.Years.DeleteAsync(yearId)).MessageKey);

            var later = await scope.Years.CreateAsync(Year(2027));
            Assert.True((await scope.Years.DeleteAsync(later.Value)).Succeeded);
        }

        [Fact]
        public async Task Overlapping_periods_are_checked_on_save_and_class_days_are_computed()
        {
            var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var yearId = await CreateYearAsync(sp, school, Year(2026, WeekMode.AlternatingAB));

            await using var scope = await UserScope.CreateAsync(sp, school.Manager, school.InstitutionId);
            async Task<ServiceResult> Add(CalendarPeriodInput p) => await scope.Periods.CreateAsync(yearId, p);

            Assert.True((await Add(Period(CalendarPeriodType.LearningModule, D(2026, 9, 8), D(2026, 10, 23)))).Succeeded);
            Assert.True((await Add(Period(CalendarPeriodType.Vacation, D(2026, 10, 24), D(2026, 11, 1)))).Succeeded);
            Assert.True((await Add(Period(CalendarPeriodType.PublicHoliday, D(2026, 10, 1), D(2026, 10, 1)))).Succeeded);
            Assert.True((await Add(Period(CalendarPeriodType.RecoveryDay, D(2026, 10, 3), D(2026, 10, 3), actsAs: 4))).Succeeded);

            Assert.Equal("A learning module cannot overlap a vacation.",
                (await Add(Period(CalendarPeriodType.LearningModule, D(2026, 10, 26), D(2026, 12, 18)))).MessageKey);
            Assert.Equal("The period overlaps another period of the same type.",
                (await Add(Period(CalendarPeriodType.PublicHoliday, D(2026, 10, 1), D(2026, 10, 1)))).MessageKey);
            Assert.Equal("The period must be inside the school year.",
                (await Add(Period(CalendarPeriodType.Vacation, D(2027, 8, 20), D(2027, 9, 5)))).MessageKey);

            var calendar = (await scope.Calendar.GetCalendarAsync(yearId))!;
            var summary = calendar.GetSummary();
            // 34 module days - 1 holiday + 1 recovery Saturday.
            Assert.Equal(34, summary.RegularTimetableDays);
            Assert.Equal(DayOfWeek.Thursday, (await scope.Calendar.GetDayAsync(yearId, D(2026, 10, 3)))!.EffectiveDayOfWeek);
            Assert.Equal(WeekType.B, (await scope.Calendar.GetDayAsync(D(2026, 10, 26)))!.WeekType);
            Assert.False((await scope.Calendar.GetDayAsync(D(2026, 10, 1)))!.IsActivityDay);
        }
    }
}
