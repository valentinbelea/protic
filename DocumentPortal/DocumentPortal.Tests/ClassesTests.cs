using DocumentPortal.Models;
using DocumentPortal.Models.Classes;
using DocumentPortal.Models.Infrastructure;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Models.Structure;
using DocumentPortal.Models.Subjects;
using DocumentPortal.Models.Teachers;
using DocumentPortal.Services;
using DocumentPortal.Services.Classes;
using DocumentPortal.Services.Subjects;
using DocumentPortal.ViewModels.Classes;
using DocumentPortal.ViewModels.SchoolYears;
using DocumentPortal.ViewModels.Shifts;
using DocumentPortal.ViewModels.Structure;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Tests
{
    /// <summary>Stage 3.2: classes, generation, groups of students, group conflicts, home rooms and promotion.</summary>
    [Collection(DatabaseCollection.Name)]
    public class ClassesTests
    {
        private readonly TestDatabase _db;
        public ClassesTests(TestDatabase db) => _db = db;

        private static int _yearOffset;
        private static int NextYear() => 2200 + Interlocked.Increment(ref _yearOffset) * 3;

        private sealed record School(int InstitutionId, Dictionary<string, User> Users)
        {
            public User Admin => Users[InstitutionRoleCodes.InstitutionAdmin];
            public User Manager => Users[InstitutionRoleCodes.TimetableManager];
            public User Secretariat => Users[InstitutionRoleCodes.Secretariat];
            public User Director => Users[InstitutionRoleCodes.Director];
            public User Viewer => Users[InstitutionRoleCodes.Viewer];
        }

        /// <summary>A school with a cycle (V–VIII or IX–XII), a year, a morning and an afternoon shift.</summary>
        private sealed record Setup(School School, int Year, List<int> Levels, int CycleId, int Morning, int Afternoon);

        private async Task<School> SchoolAsync(ServiceProvider sp)
        {
            var platformAdmin = await _db.CreateUserAsync(TestData.Unique("padmin"), "Admin");
            var users = new Dictionary<string, User>();
            foreach (var role in new[]
                     {
                         InstitutionRoleCodes.InstitutionAdmin, InstitutionRoleCodes.TimetableManager, InstitutionRoleCodes.Secretariat,
                         InstitutionRoleCodes.Director, InstitutionRoleCodes.Viewer
                     })
                users[role] = await _db.CreateUserAsync(TestData.Unique(role.ToLowerInvariant()[..4]));
            await using var scope = await UserScope.CreateAsync(sp, platformAdmin);
            var created = await scope.Institutions.CreateAsync(TestData.Institution());
            Assert.True(created.Succeeded, created.MessageKey);
            foreach (var (role, user) in users)
                await Ok(scope.Members.AddMemberAsync(created.Value, user.Username, new[] { role }));
            return new School(created.Value, users);
        }

        private static Task<UserScope> As(ServiceProvider sp, School school, User user) => UserScope.CreateAsync(sp, user, school.InstitutionId);

        private static async Task<int> YearAsync(ServiceProvider sp, School school, int startYear)
        {
            await using var scope = await As(sp, school, school.Manager);
            return await Ok(scope.Years.CreateAsync(new SchoolYearInput
            {
                Name = $"{startYear}-{startYear + 1}", StartDate = new DateOnly(startYear, 9, 1), EndDate = new DateOnly(startYear + 1, 6, 30),
                WorkingDays = new List<int> { 1, 2, 3, 4, 5 }
            }));
        }

        private static ShiftInput Shift(string code, int hour, int count = 6) => new()
        {
            Code = code, Name = code, Color = "#DCE8FB", StartTime = new TimeOnly(hour, 0), LessonDurationMinutes = 50, BreakDurationMinutes = 10, MaxLessonsPerDay = count
        };

        /// <summary>Levels from <paramref name="from"/> to <paramref name="to"/>; the morning shift is the default of every level.</summary>
        private async Task<Setup> SetupAsync(ServiceProvider sp, int from = 5, int to = 8, School? school = null, bool defaults = true)
        {
            school ??= await SchoolAsync(sp);
            var year = await YearAsync(sp, school, NextYear());
            await using var scope = await As(sp, school, school.Admin);
            var cycle = await Ok(scope.Cycles.CreateAsync(new EducationCycleInput { Code = TestData.Unique("C")[..8], Name = TestData.Unique("Ciclu"), GradeFrom = from, GradeTo = to, Color = "#DCE8FB" }));
            var levels = await scope.Db.GradeLevels.Where(l => l.EducationCycleId == cycle).OrderBy(l => l.GradeNumber).Select(l => l.Id).ToListAsync();
            var morning = await Ok(scope.Shifts.CreateAsync(year, Shift("DIM", 8)));
            var afternoon = await Ok(scope.Shifts.CreateAsync(year, Shift("AMZ", 14)));
            if (defaults)
            {
                var input = new LevelShiftsSaveInput { SchoolYearId = year };
                foreach (var l in levels) input.Rows.Add(new() { GradeLevelId = l, ShiftId = morning });
                await Ok(scope.Shifts.SaveLevelsAsync(input));
            }
            return new Setup(school, year, levels, cycle, morning, afternoon);
        }

        private static async Task<T> Ok<T>(Task<ServiceResult<T>> call)
        {
            var result = await call;
            Assert.True(result.Succeeded, result.MessageKey + " " + result.Field + " " + string.Join("; ", result.Details.Select(d => d.Key + " " + string.Join(",", d.Args))));
            return result.Value!;
        }

        private static async Task Ok(Task<ServiceResult> call)
        {
            var result = await call;
            Assert.True(result.Succeeded, result.MessageKey + " " + result.Field + " " + string.Join("; ", result.Details.Select(d => d.Key)));
        }

        private static ClassInput Class(int level, string suffix, int students = 28, int? shift = null) =>
            new() { GradeLevelId = level, Suffix = suffix, StudentCount = students, ShiftId = shift };

        private static async Task<int> RoomAsync(UserScope scope, string code, short capacity, bool active = true, short? equipped = null, int? roomTypeId = null)
        {
            var room = new Room
            {
                InstitutionId = scope.Tenant.InstitutionId!.Value, Code = code, Name = code, RoomTypeId = roomTypeId ?? RoomCompatibility.GeneralRoomTypeId,
                Capacity = capacity, EquippedSeats = equipped, IsActive = active, CreatedAt = DateTime.UtcNow
            };
            scope.Db.Rooms.Add(room);
            await scope.Db.SaveChangesAsync();
            return room.Id;
        }

        private static async Task<int> TeacherAsync(UserScope scope, string name, int? activeInYear)
        {
            var teacher = new Teacher { FirstName = name, LastName = "Test", CreatedAt = DateTime.UtcNow };
            var ti = new TeacherInstitution
            {
                Teacher = teacher, InstitutionId = scope.Tenant.InstitutionId!.Value, ShortCode = TestData.Unique("T")[..6], DisplayName = name, CreatedAt = DateTime.UtcNow
            };
            if (activeInYear != null)
                ti.YearSettings.Add(new TeacherYearSetting { InstitutionId = ti.InstitutionId, SchoolYearId = activeInYear.Value, IsActive = true, CreatedAt = DateTime.UtcNow });
            scope.Db.TeacherInstitutions.Add(ti);
            await scope.Db.SaveChangesAsync();
            return ti.Id;
        }

        // ------------------------------------------------------------------ pure rules

        [Fact]
        public void Suffixes_run_A_to_Z_then_AA_and_fill_the_gaps_first()
        {
            Assert.Equal("A", ClassSuffixes.At(0));
            Assert.Equal("Z", ClassSuffixes.At(25));
            Assert.Equal("AA", ClassSuffixes.At(26));
            Assert.Equal("AB", ClassSuffixes.At(27));
            Assert.Equal("BA", ClassSuffixes.At(52));
            Assert.Equal(27, ClassSuffixes.IndexOf("AB"));
            Assert.Null(ClassSuffixes.IndexOf("1"));

            Assert.Equal(new[] { "C", "D", "E", "F", "G" }, ClassSuffixes.Missing(new[] { "A", "B" }, 7));
            Assert.Equal(new[] { "B", "D" }, ClassSuffixes.Missing(new[] { "A", "C" }, 4));
            Assert.Empty(ClassSuffixes.Missing(new[] { "A", "B", "C" }, 2));
            Assert.Equal(28, ClassSuffixes.Missing(Array.Empty<string>(), 28).Count);
            Assert.Equal("AB", ClassSuffixes.Missing(Array.Empty<string>(), 28).Last());
        }

        [Fact]
        public void Groups_are_split_in_a_balanced_way()
        {
            Assert.Equal(new[] { 15, 15 }, GroupMath.Split(30, 2));
            Assert.Equal(new[] { 15, 14 }, GroupMath.Split(29, 2));
            Assert.Equal(new[] { 11, 10, 10 }, GroupMath.Split(31, 3));
            Assert.Equal(3, GroupMath.CountByCapacity(30, 12));
            Assert.Equal(new[] { 10, 10, 10 }, GroupMath.Split(30, GroupMath.CountByCapacity(30, 12)));
            Assert.Equal(2, GroupMath.CountByCapacity(28, 15));
            // Rebalancing keeps the proportions and the new total.
            Assert.Equal(new[] { 16, 16 }, GroupMath.Rebalance(new[] { 15, 15 }, 32));
            Assert.Equal(32, GroupMath.Rebalance(new[] { 20, 10 }, 32).Sum());
            Assert.Equal(new[] { 11, 10, 10 }, GroupMath.Rebalance(new[] { 0, 0, 0 }, 31));
        }

        [Fact]
        public void Group_conflicts_follow_the_rules_of_sets()
        {
            var cls = StudentAudience.Class(1);
            var info1 = StudentAudience.Group(1, setId: 10, groupId: 100);
            var info2 = StudentAudience.Group(1, setId: 10, groupId: 101);
            var german = StudentAudience.Group(1, setId: 20, groupId: 200);
            var otherClassGroup = StudentAudience.Group(2, setId: 30, groupId: 300);

            Assert.True(StudentGroupConflictService.ConflictOf(cls, info1));            // whole class vs. its group
            Assert.True(StudentGroupConflictService.ConflictOf(info1, info1));          // a group, two activities
            Assert.False(StudentGroupConflictService.ConflictOf(info1, info2));         // same set: in parallel
            Assert.True(StudentGroupConflictService.ConflictOf(info1, german));         // different sets of the class
            Assert.False(StudentGroupConflictService.ConflictOf(info1, otherClassGroup)); // different classes
            Assert.False(StudentGroupConflictService.ConflictOf(cls, StudentAudience.Class(2)));
            Assert.Equal(AudienceRelation.SameSet, StudentGroupConflictService.RelationOf(info1, info2));

            Assert.Null(StudentGroupConflictService.Check(1, "Info", true, new[] { 15, 14 }, 29));
            Assert.Equal(StudentGroupConflictService.SetIncomplete, StudentGroupConflictService.Check(1, "Info", true, new[] { 15, 13 }, 29)!.MessageKey);
            Assert.Null(StudentGroupConflictService.Check(1, "Religie", false, new[] { 5 }, 29));
            Assert.Equal(StudentGroupConflictService.SetTooLarge, StudentGroupConflictService.Check(1, "Religie", false, new[] { 30 }, 29)!.MessageKey);
        }

        // ------------------------------------------------------------------ classes

        [Fact]
        public async Task A_class_gets_its_name_and_the_default_shift_of_its_level_and_keeps_a_custom_shift()
        {
            await using var sp = _db.BuildServices();
            var s = await SetupAsync(sp);
            await using var scope = await As(sp, s.School, s.School.Manager);

            var a = (await Ok(scope.Classes.CreateAsync(s.Year, Class(s.Levels[0], " a")))).Id;
            var b = (await Ok(scope.Classes.CreateAsync(s.Year, Class(s.Levels[0], "B", shift: s.Afternoon)))).Id;
            var cA = await scope.Db.StudentClasses.AsNoTracking().SingleAsync(c => c.Id == a);
            Assert.Equal(("V A", s.Morning, true), (cA.DisplayName, cA.ShiftId, cA.IsShiftInherited));
            var cB = await scope.Db.StudentClasses.AsNoTracking().SingleAsync(c => c.Id == b);
            Assert.Equal((s.Afternoon, false), (cB.ShiftId, cB.IsShiftInherited));

            // Same level and suffix: refused.
            var dup = await scope.Classes.CreateAsync(s.Year, Class(s.Levels[0], "A"));
            Assert.Equal(StudentClassService.DuplicateClass, dup.MessageKey);

            // The default of the level moves to the afternoon: the inherited class follows, the custom one stays.
            var third = await Ok(scope.Shifts.CreateAsync(s.Year, Shift("SEARA", 17, 4)));
            await using (var admin = await As(sp, s.School, s.School.Admin))
            {
                var moved = await Ok(admin.Shifts.SaveLevelsAsync(new LevelShiftsSaveInput
                    { SchoolYearId = s.Year, UpdateInheritedClasses = true, Rows = { new() { GradeLevelId = s.Levels[0], ShiftId = third } } }));
                Assert.Equal(1, moved);
            }
            Assert.Equal(third, await scope.Db.StudentClasses.Where(c => c.Id == a).Select(c => c.ShiftId).SingleAsync());
            Assert.Equal(s.Afternoon, await scope.Db.StudentClasses.Where(c => c.Id == b).Select(c => c.ShiftId).SingleAsync());

            // Without the update the inherited class keeps its shift and becomes custom.
            await using (var admin = await As(sp, s.School, s.School.Admin))
                await Ok(admin.Shifts.SaveLevelsAsync(new LevelShiftsSaveInput
                    { SchoolYearId = s.Year, UpdateInheritedClasses = false, Rows = { new() { GradeLevelId = s.Levels[0], ShiftId = s.Morning } } }));
            var after = await scope.Db.StudentClasses.AsNoTracking().SingleAsync(c => c.Id == a);
            Assert.Equal((third, false), (after.ShiftId, after.IsShiftInherited));

            // A shift used by classes is not deleted.
            await using (var admin = await As(sp, s.School, s.School.Admin))
                Assert.False((await admin.Shifts.DeleteAsync(third)).Succeeded);
        }

        [Fact]
        public async Task A_level_without_a_default_shift_requires_a_shift_and_specializations_follow_the_cycle()
        {
            await using var sp = _db.BuildServices();
            var s = await SetupAsync(sp, 9, 10, defaults: false);
            await using var scope = await As(sp, s.School, s.School.Admin);
            var noShift = await scope.Classes.CreateAsync(s.Year, Class(s.Levels[0], "A"));
            Assert.Equal(ClassRules.NoDefaultShift, noShift.MessageKey);
            Assert.Equal("Input.ShiftId", noShift.Field);

            // A specialization of a track that is not used in the cycle is refused.
            var inst = s.School.InstitutionId;
            var track = new EducationTrack { InstitutionId = inst, Code = TestData.Unique("T")[..8], Name = TestData.Unique("Teoretica"), CreatedAt = DateTime.UtcNow };
            var profile = new Profile { InstitutionId = inst, Code = TestData.Unique("P")[..8], Name = "Real", EducationTrack = track, CreatedAt = DateTime.UtcNow };
            var spec = new Specialization { InstitutionId = inst, Code = TestData.Unique("S")[..8], Name = "Matematică-informatică", ShortName = "MI", Profile = profile, CreatedAt = DateTime.UtcNow };
            var intensive = new StudyRegime { InstitutionId = inst, Code = "INTENSIV", Name = "Intensiv", CreatedAt = DateTime.UtcNow };
            scope.Db.AddRange(track, profile, spec, intensive);
            await scope.Db.SaveChangesAsync();
            var input = Class(s.Levels[0], "A", shift: s.Morning);
            input.SpecializationId = spec.Id;
            Assert.Equal(ClassRules.SpecOutsideCycle, (await scope.Classes.CreateAsync(s.Year, input)).MessageKey);
            scope.Db.EducationTrackCycles.Add(new EducationTrackCycle { InstitutionId = inst, EducationTrackId = track.Id, EducationCycleId = s.CycleId });
            await scope.Db.SaveChangesAsync();

            // Intensive regime: the teaching language is dropped, the intensive subject kept.
            input.StudyRegimeId = intensive.Id;
            input.TeachingLanguage = "Germană";
            var id = (await Ok(scope.Classes.CreateAsync(s.Year, input))).Id;
            var cls = await scope.Db.StudentClasses.AsNoTracking().SingleAsync(c => c.Id == id);
            Assert.Equal((spec.Id, (string?)null), (cls.SpecializationId!.Value, cls.TeachingLanguage));
            var item = (await Ok(scope.Classes.ListAsync(s.Year, new ClassFilter()))).Items.Single();
            Assert.Contains(ClassProblems.NoIntensiveSubject, item.Problems);
            Assert.Contains(ClassProblems.NoRoom, item.Problems);
            Assert.Equal(("MI", "Real"), (item.SpecializationShort, item.ProfileName));

            // The other level of the cycle uses specializations too: a class without one is incomplete.
            await Ok(scope.Classes.CreateAsync(s.Year, Class(s.Levels[1], "A", shift: s.Morning)));
            var list = await Ok(scope.Classes.ListAsync(s.Year, new ClassFilter { Incomplete = true, LevelId = s.Levels[1] }));
            Assert.Contains(ClassProblems.NoSpecialization, list.Items.Single().Problems);
        }

        [Fact]
        public async Task Generation_reaches_the_desired_total_fills_gaps_and_rechecks_duplicates()
        {
            await using var sp = _db.BuildServices();
            var s = await SetupAsync(sp, 9, 10);
            await using var scope = await As(sp, s.School, s.School.Manager);
            await Ok(scope.Classes.CreateAsync(s.Year, Class(s.Levels[0], "A")));
            await Ok(scope.Classes.CreateAsync(s.Year, Class(s.Levels[0], "B")));
            await Ok(scope.Classes.CreateAsync(s.Year, Class(s.Levels[1], "A")));
            await Ok(scope.Classes.CreateAsync(s.Year, Class(s.Levels[1], "C")));

            var preview = await Ok(scope.Classes.PreviewGenerationAsync(s.Year, new[]
            {
                new GenerateLevelInput { GradeLevelId = s.Levels[0], Selected = true, DesiredTotal = 7, StudentCount = 26 },
                new GenerateLevelInput { GradeLevelId = s.Levels[1], Selected = true, DesiredTotal = 4, StudentCount = 30, ShiftId = s.Afternoon }
            }));
            Assert.Equal("IX C, IX D, IX E, IX F, IX G, X B, X D", string.Join(", ", preview.Rows.Select(r => r.DisplayName)));
            Assert.All(preview.Rows.Where(r => r.Level.Id == s.Levels[0]), r => Assert.Equal((s.Morning, true, 26), (r.Input.ShiftId!.Value, r.Input.ShiftInherited, r.Input.StudentCount!.Value)));
            Assert.All(preview.Rows.Where(r => r.Level.Id == s.Levels[1]), r => Assert.Equal((s.Afternoon, false), (r.Input.ShiftId!.Value, r.Input.ShiftInherited)));
            Assert.Equal(0, await scope.Db.StudentClasses.CountAsync(c => c.SchoolYearId == s.Year && c.StudentCount == 26)); // nothing saved yet

            // A level already at the total adds nothing.
            Assert.False((await scope.Classes.PreviewGenerationAsync(s.Year, new[] { new GenerateLevelInput { GradeLevelId = s.Levels[1], Selected = true, DesiredTotal = 2 } })).Succeeded);

            // Meanwhile somebody adds IX E: the save rechecks and adds nothing.
            await Ok(scope.Classes.CreateAsync(s.Year, Class(s.Levels[0], "E")));
            var rows = preview.Rows.Select(r => r.Input).ToList();
            var refused = await scope.Classes.GenerateAsync(s.Year, rows);
            Assert.False(refused.Succeeded);
            Assert.Contains(refused.Details, d => d.Args.OfType<ServiceMessage>().Any(m => m.Key == StudentClassService.DuplicateClass));
            Assert.Equal(5, await scope.Db.StudentClasses.CountAsync(c => c.SchoolYearId == s.Year));

            // The row deselected (and a suffix edited): saved in one go.
            rows.Single(r => r.Suffix == "E" && r.GradeLevelId == s.Levels[0]).Selected = false;
            rows.Single(r => r.Suffix == "G").Suffix = "h";
            Assert.Equal(6, await Ok(scope.Classes.GenerateAsync(s.Year, rows)));
            var names = await scope.Db.StudentClasses.Where(c => c.SchoolYearId == s.Year).Select(c => c.DisplayName).ToListAsync();
            Assert.Equal(11, names.Count);
            Assert.Contains("IX H", names);
            Assert.DoesNotContain("IX G", names);
        }

        [Fact]
        public async Task Home_rooms_must_be_active_and_large_enough_and_overlapping_shifts_are_reported()
        {
            await using var sp = _db.BuildServices();
            var s = await SetupAsync(sp);
            await using var scope = await As(sp, s.School, s.School.Secretariat);
            var small = await RoomAsync(scope, "S1", 20);
            var big = await RoomAsync(scope, "S2", 32);
            var closed = await RoomAsync(scope, "S3", 40, active: false);

            var input = Class(s.Levels[0], "A", 28);
            input.HomeRoomId = small;
            Assert.Equal(ClassRules.RoomTooSmall, (await scope.Classes.CreateAsync(s.Year, input)).MessageKey);
            input.HomeRoomId = closed;
            Assert.Equal(ClassRules.RoomMissing, (await scope.Classes.CreateAsync(s.Year, input)).MessageKey);
            input.HomeRoomId = big;
            var a = (await Ok(scope.Classes.CreateAsync(s.Year, input))).Id;
            var b = (await Ok(scope.Classes.CreateAsync(s.Year, Class(s.Levels[0], "B", 25)))).Id;
            var c = (await Ok(scope.Classes.CreateAsync(s.Year, Class(s.Levels[1], "A", 25, s.Afternoon)))).Id;

            // Assignment: same (morning) shift → reported; afternoon (no overlap: 08:00–13:50 vs 14:00–19:50) → silent.
            Assert.Equal(new[] { "V A" }, await Ok(scope.ClassRooms.AssignAsync(new RoomAssignInput { ClassId = b, RoomId = big })));
            Assert.Empty(await Ok(scope.ClassRooms.AssignAsync(new RoomAssignInput { ClassId = c, RoomId = big })));
            Assert.False((await scope.ClassRooms.AssignAsync(new RoomAssignInput { ClassId = c, RoomId = small })).Succeeded);
            Assert.False((await scope.ClassRooms.AssignAsync(new RoomAssignInput { ClassId = c, RoomId = closed })).Succeeded);

            var board = await Ok(scope.ClassRooms.GetBoardAsync(s.Year));
            Assert.DoesNotContain((Math.Min(s.Morning, s.Afternoon), Math.Max(s.Morning, s.Afternoon)), board.OverlappingShifts);
            var roomBig = board.Rooms.Single(r => r.Room.Id == big);
            Assert.Equal(3, roomBig.Uses.Count);
            Assert.Equal(RoomFit.SharedOverlap, board.Fit(board.Classes.Single(x => x.Id == a), roomBig));
            Assert.Equal(RoomFit.Fits, board.Fit(board.Classes.Single(x => x.Id == c), roomBig));
            Assert.Equal(RoomFit.TooSmall, board.Fit(board.Classes.Single(x => x.Id == a), board.Rooms.Single(r => r.Room.Id == small)));
            Assert.Equal(RoomFit.Inactive, board.Fit(board.Classes.Single(x => x.Id == a), board.Rooms.Single(r => r.Room.Id == closed)));

            // An afternoon shift that starts earlier overlaps the morning on the working days.
            var noon = await Ok((await As(sp, s.School, s.School.Admin)).Shifts.CreateAsync(s.Year, Shift("PRANZ", 12)));
            var board2 = await Ok(scope.ClassRooms.GetBoardAsync(s.Year));
            Assert.True(board2.Overlap(s.Morning, noon));
            Assert.False(board2.Overlap(s.Morning, s.Afternoon));

            // Raising the class above the room capacity is refused while the room stays.
            var tooMany = Class(s.Levels[0], "A", 33);
            tooMany.HomeRoomId = big;
            Assert.Equal(ClassRules.RoomTooSmall, (await scope.Classes.UpdateAsync(a, tooMany, null)).MessageKey);
        }

        [Fact]
        public async Task Form_teachers_must_be_active_in_the_year_and_double_roles_are_reported()
        {
            await using var sp = _db.BuildServices();
            var s = await SetupAsync(sp);
            await using var scope = await As(sp, s.School, s.School.Manager);
            var active = await TeacherAsync(scope, "Ionescu Ana", s.Year);
            var notInYear = await TeacherAsync(scope, "Popescu Dan", null);

            var input = Class(s.Levels[0], "A");
            input.FormTeacherInstitutionId = notInYear;
            Assert.Equal(ClassRules.TeacherNotEligible, (await scope.Classes.CreateAsync(s.Year, input)).MessageKey);
            input.FormTeacherInstitutionId = active;
            Assert.Empty((await Ok(scope.Classes.CreateAsync(s.Year, input))).FormTeacherElsewhere);
            var second = Class(s.Levels[0], "B");
            second.FormTeacherInstitutionId = active;
            Assert.Equal(new[] { "V A" }, (await Ok(scope.Classes.CreateAsync(s.Year, second))).FormTeacherElsewhere);
            var lookups = await scope.Classes.GetLookupsAsync(s.Year);
            Assert.False(lookups.Teachers.Single(t => t.Id == notInYear).Eligible);
            Assert.Equal(2, lookups.Teachers.Single(t => t.Id == active).FormTeacherOf.Count);
        }

        // ------------------------------------------------------------------ groups

        [Fact]
        public async Task Groups_are_generated_balanced_from_a_count_a_capacity_or_a_room_and_counts_are_kept_consistent()
        {
            await using var sp = _db.BuildServices();
            var s = await SetupAsync(sp);
            await using var scope = await As(sp, s.School, s.School.Manager);
            var cls = (await Ok(scope.Classes.CreateAsync(s.Year, Class(s.Levels[0], "A", 29)))).Id;

            var byCount = await Ok(scope.Groups.PreviewGenerationAsync(cls, new GenerateGroupsInput { SetName = "Informatică", Mode = "count", GroupCount = 2 }));
            Assert.Equal(new[] { 15, 14 }, byCount.Rows.Select(r => r.StudentCount));
            var byCapacity = await Ok(scope.Groups.PreviewGenerationAsync(cls, new GenerateGroupsInput { SetName = "Lab", Mode = "capacity", MaxPerGroup = 12 }));
            Assert.Equal(new[] { 10, 10, 9 }, byCapacity.Rows.Select(r => r.StudentCount));

            // An IT lab with 15 equipped seats, required by the subject: at least 2 groups.
            var inst = s.School.InstitutionId;
            var labType = await scope.Db.RoomTypes.Where(t => t.Code != "GENERAL").Select(t => t.Id).FirstAsync();
            var subject = new Subject { InstitutionId = inst, Code = TestData.Unique("INF")[..8], Name = "Informatică", Abbreviation = "INF", CreatedAt = DateTime.UtcNow };
            subject.RoomRequirements.Add(new SubjectRoomRequirement { InstitutionId = inst, RoomTypeId = labType, Level = RoomRequirementLevel.Mandatory, RequiresEquippedSeat = true, CreatedAt = DateTime.UtcNow });
            scope.Db.Subjects.Add(subject);
            await scope.Db.SaveChangesAsync();
            var lab = await RoomAsync(scope, "LAB1", 30, equipped: 15, roomTypeId: labType);
            var classroom = await RoomAsync(scope, "C1", 30);
            var byRoom = await Ok(scope.Groups.PreviewGenerationAsync(cls, new GenerateGroupsInput { SetName = "Informatică", Mode = "room", RoomId = lab, SubjectIds = { subject.Id } }));
            Assert.Equal((15, 2), (byRoom.EffectiveCapacity!.Value, byRoom.Rows.Count));
            Assert.False((await scope.Groups.PreviewGenerationAsync(cls, new GenerateGroupsInput { SetName = "X", Mode = "room", RoomId = classroom, SubjectIds = { subject.Id } })).Succeeded);

            var input = new GenerateGroupsInput { SetName = "Informatică", SubjectIds = { subject.Id }, Rows = byRoom.Rows.ToList() };
            var setId = await Ok(scope.Groups.GenerateAsync(cls, input));
            var view = await Ok(scope.Groups.GetClassAsync(cls));
            var set = view.Sets.Single();
            Assert.Equal((29, (GroupSetProblem?)null), (set.ActiveTotal, set.Problem));
            Assert.Equal(subject.Id, set.Subjects.Single().SubjectId);

            // The same name again: refused without confirmation, replaced with it.
            Assert.Equal(ServiceErrorKind.Conflict, (await scope.Groups.GenerateAsync(cls, input)).ErrorKind);
            input.ReplaceExisting = true;
            var replaced = await Ok(scope.Groups.GenerateAsync(cls, input));
            Assert.NotEqual(setId, replaced);
            Assert.Single((await Ok(scope.Groups.GetClassAsync(cls))).Sets);

            // Counts: the total of a complete set is preserved; a different total is refused.
            var groups = (await Ok(scope.Groups.GetClassAsync(cls))).Sets.Single().Groups;
            await Ok(scope.Groups.SaveCountsAsync(new GroupCountsInput { SetId = replaced, Groups = { new() { Id = groups[0].Id, StudentCount = 20 }, new() { Id = groups[1].Id, StudentCount = 9 } } }));
            Assert.False((await scope.Groups.SaveCountsAsync(new GroupCountsInput { SetId = replaced, Groups = { new() { Id = groups[0].Id, StudentCount = 20 }, new() { Id = groups[1].Id, StudentCount = 10 } } })).Succeeded);

            // The class grows: the set is reported, not changed; rebalancing is explicit.
            var update = Class(s.Levels[0], "A", 32);
            var outcome = await Ok(scope.Classes.UpdateAsync(cls, update, null));
            Assert.Equal(StudentGroupConflictService.SetIncomplete, outcome.AffectedSets.Single().MessageKey);
            Assert.Equal(29, (await Ok(scope.Groups.GetClassAsync(cls))).Sets.Single().ActiveTotal);
            await Ok(scope.Groups.RebalanceAsync(replaced));
            Assert.Equal(new[] { 22, 10 }, (await Ok(scope.Groups.GetClassAsync(cls))).Sets.Single().Groups.Select(g => g.StudentCount));

            // A second set of the same class (languages, one subject per group) conflicts with the first one.
            var german = await Ok(scope.Groups.CreateSetAsync(cls, new GroupSetInput { Name = "Limba a doua" }));
            await Ok(scope.Groups.CreateGroupAsync(german, new GroupInput { Code = "G", Name = "Germană", StudentCount = 20, SubjectId = subject.Id }));
            Assert.False((await scope.Groups.CreateGroupAsync(german, new GroupInput { Code = "F", Name = "Franceză", StudentCount = 13 })).Succeeded); // 33 > 32
            var g1 = await scope.GroupConflicts.GroupAudienceAsync(groups[0].Id);
            var gGerman = await scope.Db.StudentGroups.Where(g => g.StudentGroupSetId == german).Select(g => g.Id).SingleAsync();
            Assert.True(scope.GroupConflicts.Conflicts(g1!, (await scope.GroupConflicts.GroupAudienceAsync(gGerman))!));
            Assert.Single(await scope.GroupConflicts.CheckSetsAsync(cls)); // the language set has 20 of 32
        }

        // ------------------------------------------------------------------ promotion

        [Fact]
        public async Task Promotion_moves_classes_to_the_next_level_without_duplicates_and_leaves_the_source_unchanged()
        {
            await using var sp = _db.BuildServices();
            var s = await SetupAsync(sp, 5, 8);
            await using var scope = await As(sp, s.School, s.School.Manager);
            var teacherBoth = await TeacherAsync(scope, "Ionescu Ana", s.Year);
            var teacherOld = await TeacherAsync(scope, "Popescu Dan", s.Year);
            var va = Class(s.Levels[0], "A", 27);
            va.FormTeacherInstitutionId = teacherBoth;
            var vaId = (await Ok(scope.Classes.CreateAsync(s.Year, va))).Id;
            var vb = Class(s.Levels[0], "B", 25, s.Afternoon);
            vb.FormTeacherInstitutionId = teacherOld;
            var vbId = (await Ok(scope.Classes.CreateAsync(s.Year, vb))).Id;
            var viiiId = (await Ok(scope.Classes.CreateAsync(s.Year, Class(s.Levels[3], "A", 24)))).Id;
            var set = await Ok(scope.Groups.GenerateAsync(vaId, new GenerateGroupsInput { SetName = "Informatică", Rows = { new() { Code = "G1", Name = "Grupa 1", StudentCount = 14 }, new() { Code = "G2", Name = "Grupa 2", StudentCount = 13 } } }));

            // The next year: the morning is the default of every level, the afternoon of VI.
            var target = await YearAsync(sp, s.School, NextYear() + 1);
            int targetMorning, targetAfternoon;
            await using (var admin = await As(sp, s.School, s.School.Admin))
            {
                targetMorning = await Ok(admin.Shifts.CreateAsync(target, Shift("DIM", 8)));
                targetAfternoon = await Ok(admin.Shifts.CreateAsync(target, Shift("AMZ", 14)));
                var input = new LevelShiftsSaveInput { SchoolYearId = target };
                foreach (var l in s.Levels) input.Rows.Add(new() { GradeLevelId = l, ShiftId = l == s.Levels[1] ? targetAfternoon : targetMorning });
                await Ok(admin.Shifts.SaveLevelsAsync(input));
            }
            scope.Db.TeacherYearSettings.Add(new TeacherYearSetting { InstitutionId = s.School.InstitutionId, TeacherInstitutionId = teacherBoth, SchoolYearId = target, IsActive = true, CreatedAt = DateTime.UtcNow });
            await scope.Db.SaveChangesAsync();

            var promo = new PromotionInput { SourceYearId = s.Year, Options = new PromotionOptions { CopyGroups = true, CopyFormTeacher = true } };
            var preview = await Ok(scope.Promotion.PreviewAsync(target, promo));
            Assert.Equal(new[] { "VI A", "VI B" }, preview.Rows.Where(r => r.CanPromote).Select(r => r.TargetName));
            Assert.True(preview.Rows.Single(r => r.SourceClassId == viiiId).IsTerminal);
            Assert.Contains(preview.Rows.Single(r => r.SourceClassId == vbId).Notes, n => n.Key == ClassPromotionService.TeacherNotCopied);
            Assert.Equal(2, preview.ToCreate);

            Assert.Equal(2, await Ok(scope.Promotion.PromoteAsync(target, promo)));
            var created = await scope.Db.StudentClasses.AsNoTracking().Include(c => c.GroupSets).ThenInclude(g => g.Groups)
                .Where(c => c.SchoolYearId == target).OrderBy(c => c.Suffix).ToListAsync();
            Assert.Equal(new[] { "VI A", "VI B" }, created.Select(c => c.DisplayName));
            Assert.Equal((vaId, targetAfternoon, true, teacherBoth, 27), (created[0].PreviousYearClassId!.Value, created[0].ShiftId, created[0].IsShiftInherited, created[0].FormTeacherInstitutionId!.Value, (int)created[0].StudentCount));
            Assert.Null(created[1].FormTeacherInstitutionId);
            Assert.Equal(new short[] { 14, 13 }, created[0].GroupSets.Single().Groups.OrderBy(g => g.Code).Select(g => g.StudentCount));

            // Running again creates nothing; the source classes are unchanged.
            var again = await Ok(scope.Promotion.PreviewAsync(target, promo));
            Assert.Equal(0, again.ToCreate);
            Assert.All(again.Rows.Where(r => !r.IsTerminal), r => Assert.NotNull(r.AlreadyPromotedAs));
            Assert.False((await scope.Promotion.PromoteAsync(target, promo)).Succeeded);
            Assert.Equal(2, await scope.Db.StudentClasses.CountAsync(c => c.SchoolYearId == target));
            var source = await scope.Db.StudentClasses.AsNoTracking().SingleAsync(c => c.Id == vaId);
            Assert.Equal(("V A", 27, s.Morning), (source.DisplayName, (int)source.StudentCount, source.ShiftId));
            Assert.Single(await scope.Db.StudentGroupSets.Where(x => x.StudentClassId == vaId).ToListAsync());

            // A promoted class is not deleted while its successor exists.
            Assert.False((await scope.Classes.DeleteAsync(vaId)).Succeeded);

            // A class already added by hand in the target year: its row starts deselected, with a note, and blocks nothing.
            var vcId = (await Ok(scope.Classes.CreateAsync(s.Year, Class(s.Levels[0], "C", 20)))).Id;
            await Ok(scope.Classes.CreateAsync(target, Class(s.Levels[1], "C", 20, targetAfternoon)));
            var withManual = await Ok(scope.Promotion.PreviewAsync(target, promo));
            var vcRow = withManual.Rows.Single(r => r.SourceClassId == vcId);
            Assert.False(vcRow.Selected);
            Assert.Empty(vcRow.Errors);
            Assert.Contains(vcRow.Notes, n => n.Key == StudentClassService.DuplicateClass);
            Assert.False(withManual.HasErrors);
            Assert.Equal(0, withManual.ToCreate);
        }

        // ------------------------------------------------------------------ rights, closed years, isolation

        [Fact]
        public async Task Rights_closed_years_and_institution_isolation_are_enforced()
        {
            await using var sp = _db.BuildServices();
            var s = await SetupAsync(sp);
            int id;
            await using (var secretariat = await As(sp, s.School, s.School.Secretariat))
                id = (await Ok(secretariat.Classes.CreateAsync(s.Year, Class(s.Levels[0], "A")))).Id;

            foreach (var user in new[] { s.School.Director, s.School.Viewer })
            {
                await using var scope = await As(sp, s.School, user);
                Assert.True(scope.Classes.Permissions.CanView);
                Assert.Single((await Ok(scope.Classes.ListAsync(s.Year, new ClassFilter()))).Items);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Classes.CreateAsync(s.Year, Class(s.Levels[0], "B"))).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Groups.CreateSetAsync(id, new GroupSetInput { Name = "X" })).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.ClassRooms.AssignAsync(new RoomAssignInput { ClassId = id })).ErrorKind);
            }

            // Another institution sees nothing and cannot write.
            var other = await SetupAsync(sp);
            await using (var foreign = await As(sp, other.School, other.School.Admin))
            {
                Assert.Equal(ServiceErrorKind.NotFound, (await foreign.Classes.GetAsync(id)).ErrorKind);
                Assert.Equal(ServiceErrorKind.NotFound, (await foreign.Classes.UpdateAsync(id, Class(other.Levels[0], "Z"), null)).ErrorKind);
                Assert.Equal(ServiceErrorKind.NotFound, (await foreign.Groups.CreateSetAsync(id, new GroupSetInput { Name = "X" })).ErrorKind);
                Assert.Empty((await Ok(foreign.Classes.ListAsync(s.Year, new ClassFilter()))).Items);
                // A level of the other institution is not accepted.
                Assert.False((await foreign.Classes.CreateAsync(other.Year, Class(s.Levels[0], "A", shift: other.Morning))).Succeeded);
            }

            // Closed year: read only.
            await using (var db = _db.CreateContext())
                await db.SchoolYears.IgnoreQueryFilters().Where(y => y.Id == s.Year)
                    .ExecuteUpdateAsync(u => u.SetProperty(y => y.Status, SchoolYearStatus.Closed).SetProperty(y => y.IsCurrent, false));
            await using (var admin = await As(sp, s.School, s.School.Admin))
            {
                Assert.Equal(StudentClassService.ClosedYear, (await admin.Classes.CreateAsync(s.Year, Class(s.Levels[0], "B"))).MessageKey);
                Assert.Equal(StudentClassService.ClosedYear, (await admin.Classes.SetActiveAsync(id, false)).MessageKey);
                Assert.Equal(StudentClassService.ClosedYear, (await admin.Groups.CreateSetAsync(id, new GroupSetInput { Name = "X" })).MessageKey);
                Assert.Single((await Ok(admin.Classes.ListAsync(s.Year, new ClassFilter()))).Items);
            }
        }
    }
}
