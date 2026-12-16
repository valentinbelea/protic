using DocumentPortal.Models;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Models.Teachers;
using DocumentPortal.Services;
using DocumentPortal.Services.Teachers;
using DocumentPortal.ViewModels.SchoolYears;
using DocumentPortal.ViewModels.Subjects;
using DocumentPortal.ViewModels.Teachers;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Tests
{
    /// <summary>Stage 2.5: teachers, the subjects they can teach and the yearly norms.</summary>
    [Collection(DatabaseCollection.Name)]
    public class TeachersTests
    {
        private readonly TestDatabase _db;
        public TeachersTests(TestDatabase db) => _db = db;

        private static int _yearOffset;

        private sealed record School(int InstitutionId, User PlatformAdmin, Dictionary<string, User> Users)
        {
            public User Admin => Users[InstitutionRoleCodes.InstitutionAdmin];
            public User Manager => Users[InstitutionRoleCodes.TimetableManager];
            public User Secretariat => Users[InstitutionRoleCodes.Secretariat];
            public User Director => Users[InstitutionRoleCodes.Director];
            public User Teacher => Users[InstitutionRoleCodes.Teacher];
            public User Viewer => Users[InstitutionRoleCodes.Viewer];
        }

        private async Task<School> SchoolAsync(ServiceProvider sp)
        {
            var platformAdmin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            var users = new Dictionary<string, User>();
            foreach (var role in new[]
                     {
                         InstitutionRoleCodes.InstitutionAdmin, InstitutionRoleCodes.TimetableManager, InstitutionRoleCodes.Secretariat,
                         InstitutionRoleCodes.Director, InstitutionRoleCodes.Teacher, InstitutionRoleCodes.Viewer
                     })
                users[role] = await _db.CreateUserAsync(TestData.Unique(role.ToLowerInvariant()[..4]));

            await using var scope = await UserScope.CreateAsync(sp, platformAdmin);
            var created = await scope.Institutions.CreateAsync(TestData.Institution());
            Assert.True(created.Succeeded, created.MessageKey);
            foreach (var (role, user) in users)
                await Ok(scope.Members.AddMemberAsync(created.Value, user.Username, new[] { role }));
            return new School(created.Value, platformAdmin, users);
        }

        private static Task<UserScope> As(ServiceProvider sp, School school, User user) => UserScope.CreateAsync(sp, user, school.InstitutionId);

        private static async Task<int> YearAsync(ServiceProvider sp, School school, int startYear, bool saturday = false)
        {
            await using var scope = await As(sp, school, school.Manager);
            var input = new SchoolYearInput
            {
                Name = $"{startYear}-{startYear + 1}", StartDate = new DateOnly(startYear, 9, 1), EndDate = new DateOnly(startYear + 1, 6, 30),
                WorkingDays = saturday ? new List<int> { 1, 2, 3, 4, 5, 6 } : new List<int> { 1, 2, 3, 4, 5 }
            };
            return await Ok(scope.Years.CreateAsync(input));
        }

        private async Task CloseYearAsync(int yearId)
        {
            await using var db = _db.CreateContext();
            await db.SchoolYears.IgnoreQueryFilters().Where(y => y.Id == yearId)
                .ExecuteUpdateAsync(s => s.SetProperty(y => y.Status, SchoolYearStatus.Closed).SetProperty(y => y.IsCurrent, false));
        }

        private static async Task<int> SubjectAsync(UserScope scope, string code) =>
            await Ok(scope.Subjects.CreateAsync(new SubjectInput
            {
                Code = code, Name = "Disciplina " + code, Abbreviation = code[..Math.Min(code.Length, 6)], DifficultyLevel = 2,
                Color = "#DCE8FB", ActivityTypeIds = new List<int> { 1 }
            }));

        private static TeacherInput Teacher(string last, string first, string code, decimal? norm = null, int? userId = null, params int[] subjects) => new()
        {
            LastName = last, FirstName = first, ShortCode = code, Color = "#DCE8FB", Email = $"{code.ToLowerInvariant()}@scoala.ro", UserId = userId,
            SubjectIds = subjects.ToList(), PrimarySubjectId = subjects.Length > 0 ? subjects[0] : null,
            Year = new TeacherYearInput { EmploymentType = norm == null ? null : (int)EmploymentType.Titular, TeachingNormHours = norm, MaxWeeklyHours = norm == null ? null : norm + 4 }
        };

        private static async Task<T> Ok<T>(Task<ServiceResult<T>> call)
        {
            var result = await call;
            Assert.True(result.Succeeded, result.MessageKey + " " + result.Field);
            return result.Value!;
        }

        private static async Task Ok(Task<ServiceResult> call)
        {
            var result = await call;
            Assert.True(result.Succeeded, result.MessageKey + " " + result.Field);
        }

        private static int NextYear() => 2030 + Interlocked.Increment(ref _yearOffset) * 3;

        // ------------------------------------------------------------------ identity in two institutions

        [Fact]
        public async Task A_teacher_works_in_two_institutions_with_one_identity_and_separate_codes_norms_and_states()
        {
            await using var sp = _db.BuildServices();
            var a = await SchoolAsync(sp);
            var b = await SchoolAsync(sp);
            var person = await _db.CreateUserAsync(TestData.Unique("ana.popescu"));
            await using (var pa = await UserScope.CreateAsync(sp, a.PlatformAdmin))
            {
                await Ok(pa.Members.AddMemberAsync(a.InstitutionId, person.Username, new[] { InstitutionRoleCodes.Teacher }));
                await Ok(pa.Members.AddMemberAsync(b.InstitutionId, person.Username, new[] { InstitutionRoleCodes.Teacher }));
            }
            var yearA = await YearAsync(sp, a, NextYear());
            var yearB = await YearAsync(sp, b, NextYear());

            int tiA;
            await using (var scope = await As(sp, a, a.Admin))
            {
                var outcome = await Ok(scope.Teachers.CreateAsync(Teacher("Popescu", "Ana", "AP", 18, person.Id), yearA));
                Assert.False(outcome.ReusedIdentity);
                tiA = outcome.Id;
            }

            int tiB;
            await using (var scope = await As(sp, b, b.Admin))
            {
                // The account already has an identity: it is proposed and reused, not duplicated.
                var prefill = await Ok(scope.Teachers.GetUserPrefillAsync(person.Id));
                Assert.True(prefill.HasIdentity);
                Assert.True(prefill.IdentityShared);
                Assert.Equal("Popescu", prefill.LastName);

                var input = Teacher("Alt nume", "Alt prenume", "POP", 4, person.Id);
                input.Year.EmploymentType = (int)EmploymentType.Cumulative;
                var outcome = await Ok(scope.Teachers.CreateAsync(input, yearB));
                Assert.True(outcome.ReusedIdentity);
                Assert.True(outcome.IdentityKept);
                tiB = outcome.Id;

                var list = await Ok(scope.Teachers.ListAsync(new TeacherFilter(), yearB));
                var item = Assert.Single(list.Items);
                Assert.Equal("POP", item.ShortCode);
                Assert.Equal("Popescu", item.LastName); // common data kept
                Assert.True(item.IsShared);
                Assert.Equal(4m, item.Year!.TeachingNormHours);
                Assert.Equal(EmploymentType.Cumulative, item.Year.EmploymentType);

                // An admin of one institution cannot change the common data of a shared teacher.
                var edit = Teacher("Ionescu", "Ana", "POP", 4, person.Id);
                var refused = await scope.Teachers.UpdateAsync(tiB, edit, yearB, null);
                Assert.Equal(ServiceErrorKind.Validation, refused.ErrorKind);
                Assert.Equal("LastName", refused.Field);
                // Nor dissociate the account.
                var unlink = Teacher("Popescu", "Ana", "POP", 4);
                unlink.Email = "ap@scoala.ro";
                Assert.Equal("UserId", (await scope.Teachers.UpdateAsync(tiB, unlink, yearB, null)).Field);
                // Institution-specific data can be changed.
                var own = Teacher("Popescu", "Ana", "POP2", 6, person.Id);
                own.Email = "ap@scoala.ro";
                await Ok(scope.Teachers.UpdateAsync(tiB, own, yearB, null));
            }

            await using (var scope = await As(sp, a, a.Admin))
            {
                await Ok(scope.Teachers.SetActiveAsync(tiA, false));
                var list = await Ok(scope.Teachers.ListAsync(new TeacherFilter(), yearA));
                var item = Assert.Single(list.Items);
                Assert.Equal("AP", item.ShortCode);
                Assert.False(item.IsActive);
                Assert.Equal(18m, item.Year!.TeachingNormHours);
            }
            await using (var scope = await As(sp, b, b.Admin))
            {
                // Deactivation in A does not affect B; the norms are per institution.
                var item = Assert.Single((await Ok(scope.Teachers.ListAsync(new TeacherFilter(), yearB))).Items);
                Assert.True(item.IsActive);
                Assert.Equal(6m, item.Year!.TeachingNormHours);
            }

            await using var db = _db.CreateContext();
            Assert.Equal(1, await db.Teachers.IgnoreQueryFilters().CountAsync(t => t.UserId == person.Id));
            Assert.Equal(2, await db.TeacherInstitutions.IgnoreQueryFilters().CountAsync(t => t.Teacher!.UserId == person.Id));
        }

        // ------------------------------------------------------------------ isolation

        [Fact]
        public async Task Institutions_are_isolated()
        {
            await using var sp = _db.BuildServices();
            var a = await SchoolAsync(sp);
            var b = await SchoolAsync(sp);
            var yearA = await YearAsync(sp, a, NextYear());
            var yearB = await YearAsync(sp, b, NextYear());
            int tiA, subjectA;
            await using (var scope = await As(sp, a, a.Manager))
            {
                subjectA = await SubjectAsync(scope, "MATE");
                tiA = (await Ok(scope.Teachers.CreateAsync(Teacher("Ionescu", "Dan", "ID", 18, null, subjectA), yearA))).Id;
            }
            await using (var scope = await As(sp, b, b.Admin))
            {
                Assert.Empty((await Ok(scope.Teachers.ListAsync(new TeacherFilter(), yearB))).Items);
                Assert.Empty(await scope.Db.Teachers.ToListAsync());
                Assert.Equal(ServiceErrorKind.NotFound, (await scope.Teachers.GetAsync(tiA, yearB)).ErrorKind);
                Assert.Equal(ServiceErrorKind.NotFound, (await scope.Teachers.UpdateAsync(tiA, Teacher("X", "Y", "XY"), yearB, null)).ErrorKind);
                Assert.Equal(ServiceErrorKind.NotFound, (await scope.Teachers.SetActiveAsync(tiA, false)).ErrorKind);
                Assert.Equal(ServiceErrorKind.NotFound, (await scope.Teachers.RemoveAsync(tiA)).ErrorKind);
                // Year of another institution: nothing is shown or written.
                Assert.Equal(ServiceErrorKind.NotFound, (await scope.TeacherNorms.GetGridAsync(yearA)).ErrorKind);

                var matrix = await scope.TeacherSubjects.SaveAsync(new TeacherSubjectsSaveInput
                {
                    Rows = { new TeacherSubjectsRowInput { TeacherInstitutionId = tiA, SubjectIds = { subjectA }, Associated = { subjectA } } }
                });
                Assert.False(matrix.Succeeded);
                Assert.True(matrix.RowErrors.ContainsKey(tiA.ToString()));

                var norms = await scope.TeacherNorms.SaveGridAsync(new TeacherNormsSaveInput
                {
                    SchoolYearId = yearB, Rows = { new TeacherNormRowInput { TeacherInstitutionId = tiA, TeachingNormHours = 1 } }
                });
                Assert.False(norms.Succeeded);

                // A subject of another institution cannot be given to a teacher.
                var own = Teacher("Marin", "Ion", "MI", null, null, subjectA);
                Assert.Equal("SubjectIds", (await scope.Teachers.CreateAsync(own, yearB)).Field);
                // A user who is not a member of the institution cannot be associated.
                Assert.Equal("UserId", (await scope.Teachers.CreateAsync(Teacher("Marin", "Ion", "MI", null, a.Teacher.Id), yearB)).Field);
                Assert.Equal(ServiceErrorKind.NotFound, (await scope.Teachers.GetUserPrefillAsync(a.Teacher.Id)).ErrorKind);
                // The same code may be used in another institution.
                await Ok(scope.Teachers.CreateAsync(Teacher("Ionescu", "Dana", "ID"), yearB));
            }
            await using (var scope = await As(sp, a, a.Manager))
            {
                var item = Assert.Single((await Ok(scope.Teachers.ListAsync(new TeacherFilter(), yearA))).Items);
                Assert.Equal("Ionescu Dan", item.FullName);
                Assert.Single(item.Subjects);
            }
        }

        // ------------------------------------------------------------------ subjects

        [Fact]
        public async Task A_teacher_has_at_most_one_active_primary_subject()
        {
            await using var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var year = await YearAsync(sp, school, NextYear());
            await using var scope = await As(sp, school, school.Secretariat);
            var mate = await SubjectAsync(scope, "MATE");
            var fiz = await SubjectAsync(scope, "FIZ");
            var info = await SubjectAsync(scope, "INFO");
            var ti = (await Ok(scope.Teachers.CreateAsync(Teacher("Pop", "Ion", "PI", null, null, mate, fiz), year))).Id;

            async Task<Dictionary<int, bool>> Cells()
            {
                var m = await Ok(scope.TeacherSubjects.GetMatrixAsync());
                return m.Rows.Single(r => r.TeacherInstitutionId == ti).Cells.ToDictionary(c => c.Key, c => c.Value);
            }
            Assert.Equal(new Dictionary<int, bool> { [mate] = true, [fiz] = false }, await Cells());

            // A new primary demotes the old one.
            var all = new List<int> { mate, fiz, info };
            var save = await scope.TeacherSubjects.SaveAsync(new TeacherSubjectsSaveInput
            {
                Rows = { new TeacherSubjectsRowInput { TeacherInstitutionId = ti, SubjectIds = all, Associated = { mate, fiz, info }, PrimarySubjectId = info } }
            });
            Assert.True(save.Succeeded, save.Result.MessageKey);
            Assert.Equal(new Dictionary<int, bool> { [mate] = false, [fiz] = false, [info] = true }, await Cells());

            // A primary that is not associated is refused (nothing saved).
            save = await scope.TeacherSubjects.SaveAsync(new TeacherSubjectsSaveInput
            {
                Rows = { new TeacherSubjectsRowInput { TeacherInstitutionId = ti, SubjectIds = all, Associated = { mate }, PrimarySubjectId = fiz } }
            });
            Assert.False(save.Succeeded);
            Assert.Equal(3, (await Cells()).Count);

            // Unchecking the primary leaves the teacher without a primary; the dialog sets another one.
            save = await scope.TeacherSubjects.SaveAsync(new TeacherSubjectsSaveInput
            {
                Rows = { new TeacherSubjectsRowInput { TeacherInstitutionId = ti, SubjectIds = new List<int> { info }, Associated = new List<int>() } }
            });
            Assert.True(save.Succeeded);
            Assert.Equal(new Dictionary<int, bool> { [mate] = false, [fiz] = false }, await Cells());
            var edit = Teacher("Pop", "Ion", "PI", null, null, fiz, mate);
            await Ok(scope.Teachers.UpdateAsync(ti, edit, year, null));
            Assert.Equal(new Dictionary<int, bool> { [mate] = false, [fiz] = true }, await Cells());

            // The database refuses a second active primary.
            await using var db = _db.CreateContext();
            var second = await db.TeacherSubjects.IgnoreQueryFilters().SingleAsync(s => s.TeacherInstitutionId == ti && s.SubjectId == mate);
            second.IsPrimary = true;
            using var platform = db.BeginPlatformScope();
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        // ------------------------------------------------------------------ norms

        [Fact]
        public async Task Yearly_norms_are_validated_and_differ_between_years()
        {
            await using var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var start = NextYear();
            var y1 = await YearAsync(sp, school, start);
            var y2 = await YearAsync(sp, school, start + 1, saturday: true);
            await using var scope = await As(sp, school, school.Manager);
            var ti = (await Ok(scope.Teachers.CreateAsync(Teacher("Pop", "Ion", "PI", 18), y1))).Id;

            async Task<string?> Problem(int year, Action<TeacherYearInput> change)
            {
                var input = Teacher("Pop", "Ion", "PI", 18);
                change(input.Year);
                var result = await scope.Teachers.UpdateAsync(ti, input, year, null);
                return result.Succeeded ? null : result.Field;
            }
            Assert.Equal("Year.MaxWeeklyHours", await Problem(y1, v => v.MaxWeeklyHours = 10));
            Assert.Equal("Year.TeachingNormHours", await Problem(y1, v => v.TeachingNormHours = 18.3m));
            Assert.Equal("Year.TeachingNormHours", await Problem(y1, v => v.TeachingNormHours = -1));
            Assert.Equal("Year.MinDailyHours", await Problem(y1, v => { v.MinDailyHours = 6; v.MaxDailyHours = 4; }));
            Assert.Equal("Year.MaxDailyHours", await Problem(y1, v => v.MaxDailyHours = 0));
            Assert.Equal("Year.MaxGapsPerDay", await Problem(y1, v => { v.MaxGapsPerDay = 3; v.MaxGapsPerWeek = 2; }));
            Assert.Null(await Problem(y1, v => { v.MaxGapsPerDay = 0; v.MaxGapsPerWeek = 0; }));
            // Five working days: at most four free days; six working days: five.
            Assert.Equal("Year.DesiredFreeDays", await Problem(y1, v => v.DesiredFreeDays = 5));
            Assert.Null(await Problem(y2, v => { v.DesiredFreeDays = 5; v.TeachingNormHours = 9.5m; v.MaxWeeklyHours = null; }));

            var grid1 = await Ok(scope.TeacherNorms.GetGridAsync(y1));
            var grid2 = await Ok(scope.TeacherNorms.GetGridAsync(y2));
            Assert.Equal(18m, grid1.Rows.Single().Values.TeachingNormHours);
            Assert.Equal(9.5m, grid2.Rows.Single().Values.TeachingNormHours);
            Assert.Equal(9.5m, grid2.TotalNormHours);

            // A closed year is not changed: the dialog leaves it alone, the grid refuses it.
            await CloseYearAsync(y1);
            var closed = Teacher("Pop", "Ion", "PI", 2);
            await Ok(scope.Teachers.UpdateAsync(ti, closed, y1, null));
            Assert.Equal(18m, (await Ok(scope.TeacherNorms.GetGridAsync(y1))).Rows.Single().Values.TeachingNormHours);
            Assert.False((await Ok(scope.TeacherNorms.GetGridAsync(y1))).CanEdit);
            var refused = await scope.TeacherNorms.SaveGridAsync(new TeacherNormsSaveInput
            {
                SchoolYearId = y1, Rows = { new TeacherNormRowInput { TeacherInstitutionId = ti, TeachingNormHours = 2, RowVersion = grid1.Rows.Single().RowVersion } }
            });
            Assert.Equal(ServiceErrorKind.Conflict, refused.Result.ErrorKind);
            // The database refuses inconsistent values too.
            await using var db = _db.CreateContext();
            var setting = await db.TeacherYearSettings.IgnoreQueryFilters().SingleAsync(s => s.TeacherInstitutionId == ti && s.SchoolYearId == y2);
            setting.MaxWeeklyHours = 4;
            using var platform = db.BeginPlatformScope();
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        [Fact]
        public async Task The_norms_grid_saves_several_teachers_all_or_nothing()
        {
            await using var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var year = await YearAsync(sp, school, NextYear());
            await using var scope = await As(sp, school, school.Manager);
            var t1 = (await Ok(scope.Teachers.CreateAsync(Teacher("Avram", "Ana", "AA", 18), year))).Id;
            var t2 = (await Ok(scope.Teachers.CreateAsync(Teacher("Barbu", "Ion", "BI"), year))).Id;
            var t3 = (await Ok(scope.Teachers.CreateAsync(Teacher("Costea", "Dan", "CD"), year))).Id;
            var grid = await Ok(scope.TeacherNorms.GetGridAsync(year));
            Assert.Equal(new[] { true, false, false }, grid.Rows.Select(r => r.HasSetting));

            TeacherNormRowInput Row(int id, decimal? norm, int? maxDaily)
            {
                var r = grid.Rows.Single(x => x.TeacherInstitutionId == id);
                return new TeacherNormRowInput
                {
                    TeacherInstitutionId = id, RowVersion = r.RowVersion, EmploymentType = (int)EmploymentType.Substitute,
                    TeachingNormHours = norm, MaxDailyHours = maxDaily, MinDailyHours = 2, IsActive = true
                };
            }

            // Same values applied to the selected teachers; one cell is invalid → nothing is saved.
            var bulk = await scope.TeacherNorms.SaveGridAsync(new TeacherNormsSaveInput
            {
                SchoolYearId = year, Rows = { Row(t1, 18, 6), Row(t2, 18, 6), Row(t3, 18, 1) }
            });
            Assert.False(bulk.Succeeded);
            Assert.Equal(new[] { t3.ToString() }, bulk.RowErrors.Keys);
            Assert.Equal("MinDailyHours", bulk.RowErrors[t3.ToString()].Keys.Single());
            Assert.Single((await Ok(scope.TeacherNorms.GetGridAsync(year))).Rows, r => r.HasSetting);

            bulk = await scope.TeacherNorms.SaveGridAsync(new TeacherNormsSaveInput
            {
                SchoolYearId = year, Rows = { Row(t1, 18, 6), Row(t2, 18, 6), Row(t3, 12.5m, 5) }
            });
            Assert.True(bulk.Succeeded, bulk.Result.MessageKey);
            grid = await Ok(scope.TeacherNorms.GetGridAsync(year));
            Assert.All(grid.Rows, r => Assert.Equal((int)EmploymentType.Substitute, r.Values.EmploymentType));
            Assert.Equal(48.5m, grid.TotalNormHours);

            // A stale row version is refused.
            var stale = await scope.TeacherNorms.SaveGridAsync(new TeacherNormsSaveInput
            {
                SchoolYearId = year, Rows = { new TeacherNormRowInput { TeacherInstitutionId = t1, TeachingNormHours = 1, RowVersion = null } }
            });
            Assert.Equal(ServiceErrorKind.Conflict, stale.Result.ErrorKind);

            // A row emptied of every value goes back to "not specified".
            var empty = await scope.TeacherNorms.SaveGridAsync(new TeacherNormsSaveInput
            {
                SchoolYearId = year, Rows = { new TeacherNormRowInput { TeacherInstitutionId = t2, IsActive = true, RowVersion = grid.Rows.Single(r => r.TeacherInstitutionId == t2).RowVersion } }
            });
            Assert.True(empty.Succeeded);
            Assert.False((await Ok(scope.TeacherNorms.GetGridAsync(year))).Rows.Single(r => r.TeacherInstitutionId == t2).HasSetting);
        }

        [Fact]
        public async Task Norms_are_copied_from_a_previous_year_without_overwriting_by_default()
        {
            await using var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var start = NextYear();
            var previous = await YearAsync(sp, school, start);
            var target = await YearAsync(sp, school, start + 1);
            await using var scope = await As(sp, school, school.Manager);
            var mate = await SubjectAsync(scope, "MATE");
            var t1 = (await Ok(scope.Teachers.CreateAsync(Teacher("Avram", "Ana", "AA", 18, null, mate), previous))).Id;
            var t2 = (await Ok(scope.Teachers.CreateAsync(Teacher("Barbu", "Ion", "BI", 20), previous))).Id;
            var t3 = (await Ok(scope.Teachers.CreateAsync(Teacher("Costea", "Dan", "CD"), previous))).Id;
            await Ok(scope.Teachers.UpdateAsync(t2, Teacher("Barbu", "Ion", "BI", 10), target, null));

            var preview = await Ok(scope.TeacherNorms.PreviewCopyAsync(target, null));
            Assert.Equal(previous, preview.Source!.Id);
            Assert.Equal(CopyState.New, preview.Rows.Single(r => r.TeacherInstitutionId == t1).State);
            Assert.Equal(CopyState.Different, preview.Rows.Single(r => r.TeacherInstitutionId == t2).State);
            Assert.Equal(CopyState.NoSource, preview.Rows.Single(r => r.TeacherInstitutionId == t3).State);
            Assert.Equal(10m, preview.Rows.Single(r => r.TeacherInstitutionId == t2).Target!.TeachingNormHours);

            var copy = new TeacherCopyInput { SourceYearId = previous, Selected = { t1, t2, t3 } };
            var outcome = await Ok(scope.TeacherNorms.ApplyCopyAsync(target, copy));
            Assert.Equal(new TeacherCopyOutcome(1, 0, 2, 0), outcome);
            var grid = await Ok(scope.TeacherNorms.GetGridAsync(target));
            Assert.Equal(18m, grid.Rows.Single(r => r.TeacherInstitutionId == t1).Values.TeachingNormHours);
            Assert.Equal(10m, grid.Rows.Single(r => r.TeacherInstitutionId == t2).Values.TeachingNormHours);

            // Overwriting needs an explicit confirmation.
            copy.Overwrite = true;
            Assert.Equal("ConfirmOverwrite", (await scope.TeacherNorms.ApplyCopyAsync(target, copy)).Field);
            copy.ConfirmOverwrite = true;
            copy.Selected = new List<int> { t2 };
            outcome = await Ok(scope.TeacherNorms.ApplyCopyAsync(target, copy));
            Assert.Equal(new TeacherCopyOutcome(0, 1, 0, 0), outcome);
            Assert.Equal(20m, (await Ok(scope.TeacherNorms.GetGridAsync(target))).Rows.Single(r => r.TeacherInstitutionId == t2).Values.TeachingNormHours);

            // Teachers and subjects are not duplicated.
            await using var db = _db.CreateContext();
            Assert.Equal(3, await db.TeacherInstitutions.IgnoreQueryFilters().CountAsync(t => t.InstitutionId == school.InstitutionId));
            Assert.Equal(1, await db.TeacherSubjects.IgnoreQueryFilters().CountAsync(t => t.InstitutionId == school.InstitutionId));

            // A closed target year is refused.
            await CloseYearAsync(target);
            Assert.Equal(ServiceErrorKind.Conflict, (await scope.TeacherNorms.ApplyCopyAsync(target, copy)).ErrorKind);
        }

        // ------------------------------------------------------------------ accounts and rights

        [Fact]
        public async Task An_existing_account_is_associated_only_by_the_institution_admin()
        {
            await using var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var year = await YearAsync(sp, school, NextYear());
            int ti;
            await using (var scope = await As(sp, school, school.Secretariat))
            {
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Teachers.CreateAsync(Teacher("Pop", "Ion", "PI", null, school.Teacher.Id), year)).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Teachers.ListLinkableUsersAsync()).ErrorKind);
                ti = (await Ok(scope.Teachers.CreateAsync(Teacher("Pop", "Ion", "PI", 18), year))).Id;
                // A posted account is ignored for the roles that cannot associate accounts.
                await Ok(scope.Teachers.UpdateAsync(ti, Teacher("Pop", "Ion", "PI", 18, school.Teacher.Id), year, null));
                Assert.False((await Ok(scope.Teachers.GetAsync(ti, year))).Teacher.UserId.HasValue);
            }
            await using (var scope = await As(sp, school, school.Admin))
            {
                var users = await Ok(scope.Teachers.ListLinkableUsersAsync());
                Assert.Contains(users, u => u.UserId == school.Teacher.Id && u.TeacherInstitutionId == null);
                await Ok(scope.Teachers.UpdateAsync(ti, Teacher("Pop", "Ion", "PI", 18, school.Teacher.Id), year, null));
                users = await Ok(scope.Teachers.ListLinkableUsersAsync());
                Assert.Equal(ti, users.Single(u => u.UserId == school.Teacher.Id).TeacherInstitutionId);
                // The same account cannot be associated with a second teacher.
                var other = await scope.Teachers.CreateAsync(Teacher("Alt", "Profesor", "AP", null, school.Teacher.Id), year);
                Assert.Equal("UserId", other.Field);
                var second = (await Ok(scope.Teachers.CreateAsync(Teacher("Alt", "Profesor", "AP"), year))).Id;
                Assert.Equal("UserId", (await scope.Teachers.UpdateAsync(second, Teacher("Alt", "Profesor", "AP", null, school.Teacher.Id), year, null)).Field);
                // Roles are not changed by the association.
                Assert.Equal(new[] { InstitutionRoleCodes.Teacher },
                    (await scope.Db.UserInstitutionRoles.Where(r => r.UserInstitution!.UserId == school.Teacher.Id).Select(r => r.InstitutionRole!.Code).ToListAsync()));
            }

            // The teacher sees their own configuration; the viewer and the teacher do not see the contact and contract data of others.
            await using (var scope = await As(sp, school, school.Teacher))
            {
                var list = await Ok(scope.Teachers.ListAsync(new TeacherFilter(), year));
                var own = list.Items.Single(i => i.Id == ti);
                Assert.True(own.IsOwn);
                Assert.Equal(18m, own.Year!.TeachingNormHours);
                Assert.NotNull(own.Email);
                var other = list.Items.Single(i => i.Id != ti);
                Assert.Null(other.Email);
                Assert.Equal(0, list.Summary.TotalNormHours);
                var grid = await Ok(scope.TeacherNorms.GetGridAsync(year));
                Assert.Equal(ti, Assert.Single(grid.Rows).TeacherInstitutionId);
                Assert.False(grid.CanEdit);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Teachers.SetActiveAsync(ti, false)).ErrorKind);
            }
            await using (var scope = await As(sp, school, school.Viewer))
            {
                var list = await Ok(scope.Teachers.ListAsync(new TeacherFilter { WithoutNorm = true }, year));
                Assert.Equal(2, list.Items.Count); // the norm filter is ignored
                Assert.All(list.Items, i => { Assert.Null(i.Email); Assert.Null(i.Notes); Assert.Null(i.Year?.TeachingNormHours); Assert.Null(i.Username); });
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.TeacherNorms.GetGridAsync(year)).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.TeacherSubjects.SaveAsync(new TeacherSubjectsSaveInput())).Result.ErrorKind);
            }
            await using (var scope = await As(sp, school, school.Director))
            {
                var list = await Ok(scope.Teachers.ListAsync(new TeacherFilter(), year));
                Assert.All(list.Items, i => Assert.NotNull(i.Email));
                Assert.Equal(18m, list.Summary.TotalNormHours);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Teachers.CreateAsync(Teacher("D", "D", "DD"), year)).ErrorKind);
            }
        }

        [Fact]
        public async Task Removing_a_teacher_affects_only_the_institution_and_codes_are_proposed_from_initials()
        {
            await using var sp = _db.BuildServices();
            var a = await SchoolAsync(sp);
            var b = await SchoolAsync(sp);
            var person = await _db.CreateUserAsync(TestData.Unique("prof"));
            await using (var pa = await UserScope.CreateAsync(sp, a.PlatformAdmin))
            {
                await Ok(pa.Members.AddMemberAsync(a.InstitutionId, person.Username, new[] { InstitutionRoleCodes.Teacher }));
                await Ok(pa.Members.AddMemberAsync(b.InstitutionId, person.Username, new[] { InstitutionRoleCodes.Teacher }));
            }
            var yearA = await YearAsync(sp, a, NextYear());
            var oldA = await YearAsync(sp, a, NextYear());
            var yearB = await YearAsync(sp, b, NextYear());
            int tiA, plain;
            await using (var scope = await As(sp, a, a.Admin))
            {
                var mate = await SubjectAsync(scope, "MATE");
                tiA = (await Ok(scope.Teachers.CreateAsync(Teacher("Șerban", "Ana-Maria", "SAM", 18, person.Id, mate), yearA))).Id;
                Assert.Equal(("SAM2", "Șerban A.M."), await scope.Teachers.SuggestAsync("Șerban", "Ana-Maria"));
                Assert.Equal(("SAM", "Șerban A.M."), await scope.Teachers.SuggestAsync("Șerban", "Ana-Maria", tiA));
                plain = (await Ok(scope.Teachers.CreateAsync(Teacher("Fără", "Cont", "FC"), yearA))).Id;
                await Ok(scope.Teachers.UpdateAsync(plain, Teacher("Fără", "Cont", "FC", 4), oldA, null));
            }
            await using (var scope = await As(sp, b, b.Admin))
                await Ok(scope.Teachers.CreateAsync(Teacher("Șerban", "Ana-Maria", "SAM", 2, person.Id), yearB));

            // A setting in a closed year blocks the removal.
            await CloseYearAsync(oldA);
            await using (var scope = await As(sp, a, a.Manager))
            {
                Assert.Equal(ServiceErrorKind.Conflict, (await scope.Teachers.RemoveAsync(plain)).ErrorKind);
                await Ok(scope.Teachers.RemoveAsync(tiA));
                Assert.Single((await Ok(scope.Teachers.ListAsync(new TeacherFilter(), yearA))).Items);
            }
            await using (var scope = await As(sp, b, b.Admin))
            {
                var item = Assert.Single((await Ok(scope.Teachers.ListAsync(new TeacherFilter(), yearB))).Items);
                Assert.False(item.IsShared);
                Assert.Equal(2m, item.Year!.TeachingNormHours);
            }
            await using var db = _db.CreateContext();
            Assert.Equal(0, await db.TeacherSubjects.IgnoreQueryFilters().CountAsync(s => s.TeacherInstitutionId == tiA));
            Assert.Equal(0, await db.TeacherYearSettings.IgnoreQueryFilters().CountAsync(s => s.TeacherInstitutionId == tiA));
            Assert.Equal(1, await db.Teachers.IgnoreQueryFilters().CountAsync(t => t.UserId == person.Id));
        }
    }
}
