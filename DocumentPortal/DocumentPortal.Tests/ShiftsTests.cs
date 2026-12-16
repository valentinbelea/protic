using DocumentPortal.Models;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Models.Shifts;
using DocumentPortal.Services;
using DocumentPortal.Services.Shifts;
using DocumentPortal.ViewModels.SchoolYears;
using DocumentPortal.ViewModels.Shifts;
using DocumentPortal.ViewModels.Structure;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Tests
{
    /// <summary>Stage 3.1: shifts, special breaks, time slots (generation, real-time overlaps, custom days, regeneration) and levels.</summary>
    [Collection(DatabaseCollection.Name)]
    public class ShiftsTests
    {
        private readonly TestDatabase _db;
        public ShiftsTests(TestDatabase db) => _db = db;

        private static int _yearOffset;
        private static int NextYear() => 2060 + Interlocked.Increment(ref _yearOffset) * 3;

        private sealed record School(int InstitutionId, Dictionary<string, User> Users)
        {
            public User Admin => Users[InstitutionRoleCodes.InstitutionAdmin];
            public User Manager => Users[InstitutionRoleCodes.TimetableManager];
            public User Secretariat => Users[InstitutionRoleCodes.Secretariat];
            public User Director => Users[InstitutionRoleCodes.Director];
            public User Viewer => Users[InstitutionRoleCodes.Viewer];
        }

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

        private static async Task<int> YearAsync(ServiceProvider sp, School school, int startYear, bool saturday = false)
        {
            await using var scope = await As(sp, school, school.Manager);
            return await Ok(scope.Years.CreateAsync(new SchoolYearInput
            {
                Name = $"{startYear}-{startYear + 1}", StartDate = new DateOnly(startYear, 9, 1), EndDate = new DateOnly(startYear + 1, 6, 30),
                WorkingDays = saturday ? new List<int> { 1, 2, 3, 4, 5, 6 } : new List<int> { 1, 2, 3, 4, 5 }
            }));
        }

        private async Task CloseYearAsync(int yearId)
        {
            await using var db = _db.CreateContext();
            await db.SchoolYears.IgnoreQueryFilters().Where(y => y.Id == yearId)
                .ExecuteUpdateAsync(s => s.SetProperty(y => y.Status, SchoolYearStatus.Closed).SetProperty(y => y.IsCurrent, false));
        }

        private static ShiftInput Shift(string code, string name, int hour = 8, int minute = 0, int lesson = 50, int brk = 10, int count = 7,
            params (int After, int Duration)[] specials) => new()
        {
            Code = code, Name = name, Color = "#DCE8FB", StartTime = new TimeOnly(hour, minute), LessonDurationMinutes = lesson,
            BreakDurationMinutes = brk, MaxLessonsPerDay = count,
            SpecialBreaks = specials.Select(s => new ShiftBreakInput { AfterLessonNo = s.After, DurationMinutes = s.Duration, Name = "Pauza mare" }).ToList()
        };

        private static ShiftInput Morning() => Shift("DIM", "Dimineață", specials: (3, 20));

        private static async Task<T> Ok<T>(Task<ServiceResult<T>> call)
        {
            var result = await call;
            Assert.True(result.Succeeded, result.MessageKey + " " + result.Field + " " + string.Join("; ", result.Details.Select(d => d.Key)));
            return result.Value!;
        }

        private static async Task Ok(Task<ServiceResult> call)
        {
            var result = await call;
            Assert.True(result.Succeeded, result.MessageKey + " " + result.Field + " " + string.Join("; ", result.Details.Select(d => d.Key)));
        }

        private static string Times(IEnumerable<SlotTime> slots) =>
            string.Join(" ", slots.OrderBy(s => s.LessonNo).Select(s => $"{TimeSlotMath.Format(s.Start)}-{TimeSlotMath.Format(s.End)}"));

        private static string Times(IEnumerable<TimeSlot> slots) =>
            string.Join(" ", slots.OrderBy(s => s.LessonNo).Select(s => $"{s.StartTime:HH\\:mm}-{s.EndTime:HH\\:mm}"));

        private static ProgramParams Params(int start, int lesson, int brk, int count, params (int After, int Duration)[] specials) =>
            new(start, lesson, brk, count, specials.ToDictionary(s => s.After, s => s.Duration));

        // ------------------------------------------------------------------ generation (acceptance test of point 5)

        [Fact]
        public void Generation_follows_the_acceptance_example_with_the_long_break_and_no_break_after_the_last_lesson()
        {
            var result = TimeSlotMath.Generate(Params(8 * 60, 50, 10, 7, (3, 20)));

            Assert.True(result.Succeeded);
            Assert.Equal("08:00-08:50 09:00-09:50 10:00-10:50 11:10-12:00 12:10-13:00 13:10-14:00 14:10-15:00", Times(result.Slots));
            // The breaks are the gaps: 10, 10, 20 (the special break replaces the usual one), 10, 10, 10; none after lesson 7.
            var gaps = result.Slots.Zip(result.Slots.Skip(1), (a, b) => b.Start - a.End).ToList();
            Assert.Equal(new[] { 10, 10, 20, 10, 10, 10 }, gaps);
            var totals = TimeSlotMath.Totals(result.Slots);
            Assert.Equal(350, totals.LessonMinutes);
            Assert.Equal(70, totals.BreakMinutes);
            Assert.Equal(420, totals.SpanMinutes);
            Assert.Equal(15 * 60, totals.End);
            Assert.All(result.Slots, s => Assert.False(s.IsManual));
        }

        [Fact]
        public void Several_special_breaks_and_a_zero_minute_break_are_generated_in_real_time()
        {
            var result = TimeSlotMath.Generate(Params(13 * 60, 45, 5, 6, (2, 15), (4, 0)));
            Assert.Equal("13:00-13:45 13:50-14:35 14:50-15:35 15:40-16:25 16:25-17:10 17:15-18:00", Times(result.Slots));
        }

        [Fact]
        public void A_program_that_passes_midnight_is_refused()
        {
            var validation = new TimeSlotValidationService();
            var late = validation.ValidateParams(Params(22 * 60, 50, 10, 3));
            Assert.NotNull(late);
            Assert.Equal(nameof(ShiftInput.StartTime), late!.Value.Field);
            Assert.Null(validation.ValidateParams(Params(21 * 60, 50, 10, 2)));
            // 1..14 lessons, a positive lesson, a special break never after the last lesson.
            Assert.Equal(nameof(ShiftInput.MaxLessonsPerDay), validation.ValidateParams(Params(8 * 60, 50, 10, 15))!.Value.Field);
            Assert.Equal(nameof(ShiftInput.MaxLessonsPerDay), validation.ValidateParams(Params(8 * 60, 50, 10, 0))!.Value.Field);
            Assert.Equal(nameof(ShiftInput.LessonDurationMinutes), validation.ValidateParams(Params(8 * 60, 0, 10, 7))!.Value.Field);
            Assert.Equal(nameof(ShiftInput.SpecialBreaks), validation.ValidateParams(Params(8 * 60, 50, 10, 7, (7, 20)))!.Value.Field);
            Assert.Null(validation.ValidateParams(Params(8 * 60, 50, 0, 7, (6, 20))));
        }

        // ------------------------------------------------------------------ real-time overlaps

        [Fact]
        public void Overlaps_are_measured_on_real_time_not_on_lesson_numbers()
        {
            var validation = new TimeSlotValidationService();
            // Shift I, lesson 6: 13:10–14:00; shift II, lesson 1: 13:00–13:50 → 40 minutes.
            Assert.Equal(40, validation.Overlap(new Interval(13 * 60 + 10, 14 * 60), new Interval(13 * 60, 13 * 60 + 50)));
            // Touching intervals do not overlap.
            Assert.Equal(0, validation.Overlap(new Interval(13 * 60 + 10, 14 * 60), new Interval(14 * 60, 14 * 60 + 50)));
            Assert.Equal(0, validation.Overlap(new Interval(8 * 60, 9 * 60), new Interval(10 * 60, 11 * 60)));
            Assert.Equal(-10, validation.Gap(new Interval(13 * 60, 13 * 60 + 50), new Interval(13 * 60 + 40, 14 * 60)));
            Assert.Equal(20, validation.Gap(new Interval(10 * 60, 10 * 60 + 50), new Interval(11 * 60 + 10, 12 * 60)));

            var morning = TimeSlotMath.Generate(Params(8 * 60, 50, 10, 7, (3, 20))).Slots;
            var afternoon = TimeSlotMath.Generate(Params(13 * 60, 50, 10, 7)).Slots;
            var overlaps = validation.FindOverlaps(morning, afternoon);
            // 13:10–14:00 (6) with 13:00–13:50 (1): 40'; 13:10–14:00 (6) with 14:00? no; 14:10–15:00 (7) with 14:00–14:50 (2): 40'.
            Assert.Equal(new[] { (6, 1, 40), (7, 2, 40) }, overlaps.Select(o => (o.LessonA, o.LessonB, o.Minutes)));
            Assert.True(validation.AreConsecutive(morning[2], morning[3]));
            Assert.False(validation.AreConsecutive(morning[2], morning[4]));
        }

        // ------------------------------------------------------------------ fixed points (manual slots)

        [Fact]
        public void Regeneration_keeps_manual_slots_as_fixed_points_and_reports_exactly_the_incompatible_intervals()
        {
            var p = Params(8 * 60, 50, 10, 7, (3, 20));
            // Lesson 4 moved by hand to 11:20–12:10: lessons 5–7 continue after it.
            var fixedSlots = new Dictionary<int, Interval> { [4] = new(11 * 60 + 20, 12 * 60 + 10) };
            var kept = TimeSlotMath.Generate(p, fixedSlots);
            Assert.True(kept.Succeeded);
            Assert.Equal("08:00-08:50 09:00-09:50 10:00-10:50 11:20-12:10 12:20-13:10 13:20-14:10 14:20-15:10", Times(kept.Slots));
            Assert.True(kept.Slots[3].IsManual);

            // Longer lessons (60'): lesson 3 would end at 11:00 + ... and meet the fixed lesson 4.
            var longer = TimeSlotMath.Generate(Params(8 * 60, 60, 10, 7, (3, 20)) with { }, new Dictionary<int, Interval> { [4] = new(10 * 60 + 30, 11 * 60 + 20) });
            Assert.False(longer.Succeeded);
            var conflict = Assert.Single(longer.Conflicts);
            Assert.Equal(4, conflict.LessonNo);
            Assert.Equal(3, conflict.OtherLessonNo);
            Assert.Equal(new Interval(10 * 60 + 20, 11 * 60 + 20), conflict.Other);
            var text = Assert.Single(new TimeSlotValidationService().Describe(longer));
            Assert.Equal(new object[] { 3, "10:20–11:20", 4, "10:30" }, text.Args);

            // Fixed points read back from existing slots: the marked ones and every slot not where the parameters put it.
            var existing = kept.Slots.Select(s => s.LessonNo == 6 ? s with { Start = s.Start + 5, End = s.End + 5, IsManual = false } : s).ToList();
            // Lesson 7 is fixed too: it keeps its time although lesson 6 now ends later.
            Assert.Equal(new[] { 4, 6, 7 }, TimeSlotMath.FixedPoints(p, existing).Keys.OrderBy(k => k));
        }

        [Fact]
        public void A_custom_day_program_is_read_back_into_the_same_slots()
        {
            // Friday: 6 lessons of 45', usual break 5', long break 15' after lesson 3.
            var friday = TimeSlotMath.Generate(Params(8 * 60, 45, 5, 6, (3, 15))).Slots;
            var derived = TimeSlotMath.Derive(friday, Params(8 * 60, 50, 10, 7));
            Assert.Equal((8 * 60, 45, 5, 6), (derived.StartMinute, derived.LessonMinutes, derived.BreakMinutes, derived.LessonCount));
            Assert.Equal(15, derived.SpecialBreaks[3]);
            Assert.Empty(TimeSlotMath.FixedPoints(derived, friday));
            Assert.Equal(Times(friday), Times(TimeSlotMath.Generate(derived).Slots));
        }

        // ------------------------------------------------------------------ shifts in the database

        [Fact]
        public async Task A_new_shift_gets_its_standard_slots_and_codes_and_names_are_unique_per_school_year()
        {
            await using var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var year = await YearAsync(sp, school, NextYear());
            var next = await YearAsync(sp, school, NextYear());
            await using var scope = await As(sp, school, school.Manager);

            var id = await Ok(scope.Shifts.CreateAsync(year, Morning()));
            var shift = await Ok(scope.Shifts.GetAsync(id));
            Assert.Equal("08:00-08:50 09:00-09:50 10:00-10:50 11:10-12:00 12:10-13:00 13:10-14:00 14:10-15:00",
                Times(shift.TimeSlots.Where(t => t.DayOfWeek == null)));
            Assert.Equal(7, shift.MaxLessonsPerDay);
            Assert.Equal(20, Assert.Single(shift.Breaks).DurationMinutes);
            var card = Assert.Single(await Ok(scope.Shifts.ListAsync(year)));
            Assert.Equal((8 * 60, 15 * 60), (card.Totals.Start!.Value, card.Totals.End!.Value));

            Assert.Equal("Code", (await scope.Shifts.CreateAsync(year, Shift("dim", "Alt nume"))).Field);
            Assert.Equal("Name", (await scope.Shifts.CreateAsync(year, Shift("AMZ", "Dimineață"))).Field);
            // Another year may reuse them; shifts of the same year may overlap.
            await Ok(scope.Shifts.CreateAsync(next, Morning()));
            await Ok(scope.Shifts.CreateAsync(year, Shift("AMZ", "După-amiază", 13)));
            await Ok(scope.Shifts.CreateAsync(year, Shift("SER", "Seral", 14, 30, 45, 5, 5)));

            Assert.Equal("SpecialBreaks", (await scope.Shifts.CreateAsync(year, Shift("X1", "X1", specials: (7, 20)))).Field);
            Assert.Equal("SpecialBreaks", (await scope.Shifts.CreateAsync(year, Shift("X2", "X2", specials: new[] { (3, 20), (3, 30) }))).Field);
            Assert.Equal("StartTime", (await scope.Shifts.CreateAsync(year, Shift("X3", "X3", 22))).Field);

            // Effective slots of a day: the standard program when the day is not customized.
            Assert.Equal(7, (await scope.Shifts.GetEffectiveSlotsAsync(id, 3)).Count);
        }

        private static ShiftProgramsInput Programs(Shift shift, params (int? Day, IReadOnlyList<SlotTime> Slots)[] programs)
        {
            var standard = programs.Single(p => p.Day == null).Slots;
            return new ShiftProgramsInput
            {
                Id = shift.Id, RowVersion = Convert.ToBase64String(shift.RowVersion),
                StartMinute = TimeSlotMath.Minutes(shift.StartTime), LessonMinutes = shift.LessonDurationMinutes,
                BreakMinutes = shift.BreakDurationMinutes, LessonCount = standard.Count,
                SpecialBreaks = shift.Breaks.Select(b => new ShiftBreakInput { AfterLessonNo = b.AfterLessonNo, DurationMinutes = b.DurationMinutes, Name = b.Name }).ToList(),
                Programs = programs.Select(kv => new ProgramInput
                {
                    Day = kv.Day, Slots = kv.Slots.Select(s => new SlotInput { LessonNo = s.LessonNo, Start = s.Start, End = s.End, Manual = s.IsManual }).ToList()
                }).ToList()
            };
        }

        [Fact]
        public async Task Custom_days_replace_the_standard_program_and_survive_regeneration_unless_reset_explicitly()
        {
            await using var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var year = await YearAsync(sp, school, NextYear());
            await using var scope = await As(sp, school, school.Manager);
            var id = await Ok(scope.Shifts.CreateAsync(year, Morning()));
            var shift = await Ok(scope.Shifts.GetAsync(id));
            var standardIds = shift.TimeSlots.Where(t => t.DayOfWeek == null).OrderBy(t => t.LessonNo).Select(t => t.Id).ToList();

            // Friday: 6 lessons of 45', break 5'. Lesson 4 of the standard program is moved by hand (11:20).
            var friday = TimeSlotMath.Generate(Params(8 * 60, 45, 5, 6)).Slots;
            var standard = TimeSlotMath.Generate(Params(8 * 60, 50, 10, 7, (3, 20)), new Dictionary<int, Interval> { [4] = new(11 * 60 + 20, 12 * 60 + 10) }).Slots;
            var saved = await scope.Shifts.SaveProgramsAsync(new ShiftProgramsSaveInput
            {
                SchoolYearId = year, Shifts = { Programs(shift, (null, standard), (5, friday)) }
            });
            Assert.True(saved.Succeeded, string.Join("; ", saved.Problems.Select(p => p.MessageKey)));

            var fri = await scope.Shifts.GetEffectiveSlotsAsync(id, 5);
            Assert.Equal("08:00-08:45 08:50-09:35 09:40-10:25 10:30-11:15 11:20-12:05 12:10-12:55", Times(fri));
            // No lesson 7 is added from the standard program on Friday.
            Assert.Equal(6, fri.Count);
            Assert.Equal(7, (await scope.Shifts.GetEffectiveSlotsAsync(id, 1)).Count);

            shift = await Ok(scope.Shifts.GetAsync(id));
            var manual = shift.TimeSlots.Single(t => t.DayOfWeek == null && t.IsManuallyEdited);
            Assert.Equal(4, manual.LessonNo);

            // New parameters (45' lessons), keeping the manual slots: lesson 4 stays fixed; ids are kept; Friday is untouched.
            var edit = Morning();
            edit.LessonDurationMinutes = 45;
            await Ok(scope.Shifts.UpdateAsync(id, edit, shift.RowVersion));
            shift = await Ok(scope.Shifts.GetAsync(id));
            Assert.Equal("08:00-08:45 08:55-09:40 09:50-10:35 11:20-12:10 12:20-13:05 13:15-14:00 14:10-14:55",
                Times(shift.TimeSlots.Where(t => t.DayOfWeek == null)));
            Assert.Equal(standardIds, shift.TimeSlots.Where(t => t.DayOfWeek == null).OrderBy(t => t.LessonNo).Select(t => t.Id));
            Assert.Equal(6, shift.TimeSlots.Count(t => t.DayOfWeek == 5));

            // A regeneration that would overlap the fixed lesson is refused and lists the intervals.
            var tooLong = Morning();
            tooLong.LessonDurationMinutes = 70;
            var refused = await scope.Shifts.UpdateAsync(id, tooLong, shift.RowVersion);
            Assert.False(refused.Succeeded);
            Assert.NotEmpty(refused.Details);

            // Preview of a full regeneration: lesson 4 goes back; then the custom days are reset only when asked.
            var preview = await Ok(scope.Shifts.PreviewRegenerationAsync(id, RegenerationMode.Full));
            Assert.Equal(new[] { 4, 5, 6, 7 }, preview.Plan.Rows.Where(r => r.State == RegenerationRowState.Changed).Select(r => r.LessonNo));
            Assert.Equal(new[] { 5 }, preview.CustomDays);
            await Ok(scope.Shifts.RegenerateAsync(id, RegenerationMode.Full, resetCustomDays: false, shift.RowVersion));
            shift = await Ok(scope.Shifts.GetAsync(id));
            Assert.DoesNotContain(shift.TimeSlots, t => t.IsManuallyEdited && t.DayOfWeek == null);
            Assert.Equal(6, shift.TimeSlots.Count(t => t.DayOfWeek == 5));
            await Ok(scope.Shifts.RegenerateAsync(id, RegenerationMode.KeepManual, resetCustomDays: true, shift.RowVersion));
            Assert.Equal(7, (await scope.Shifts.GetEffectiveSlotsAsync(id, 5)).Count);
        }

        [Fact]
        public async Task The_editor_save_is_all_or_nothing_checks_each_program_and_detects_concurrent_changes()
        {
            await using var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var year = await YearAsync(sp, school, NextYear());
            await using var scope = await As(sp, school, school.Manager);
            var a = await Ok(scope.Shifts.GetAsync(await Ok(scope.Shifts.CreateAsync(year, Morning()))));
            var b = await Ok(scope.Shifts.GetAsync(await Ok(scope.Shifts.CreateAsync(year, Shift("AMZ", "După-amiază", 13)))));
            var goodA = TimeSlotMath.Generate(Params(7 * 60 + 30, 50, 10, 7, (3, 20))).Slots;
            // Shift B: lesson 3 overlaps lesson 2 on Tuesday; Sunday is not a working day.
            var badB = TimeSlotMath.Generate(Params(13 * 60, 50, 10, 7)).Slots.Select(s => s.LessonNo == 3 ? s with { Start = s.Start - 20 } : s).ToList();

            var input = new ShiftProgramsSaveInput { SchoolYearId = year };
            var pa = Programs(a, (null, goodA));
            pa.StartMinute = 7 * 60 + 30;
            input.Shifts.Add(pa);
            input.Shifts.Add(Programs(b, (null, TimeSlotMath.Generate(Params(13 * 60, 50, 10, 7)).Slots), (2, badB), (7, badB)));
            var result = await scope.Shifts.SaveProgramsAsync(input);
            Assert.False(result.Succeeded);
            Assert.Contains(result.Problems, p => p.ShiftId == b.Id && p.Day == 2 && p.LessonNo == 3);
            Assert.Contains(result.Problems, p => p.ShiftId == b.Id && p.Day == 7);
            // Nothing written, not even shift A.
            Assert.Equal(8 * 60, TimeSlotMath.Minutes((await Ok(scope.Shifts.GetAsync(a.Id))).StartTime));

            input.Shifts.RemoveAt(1);
            await Ok(Task.FromResult(scope.Shifts.SaveProgramsAsync(input).Result.Result));
            Assert.Equal("07:30", (await Ok(scope.Shifts.GetAsync(a.Id))).StartTime.ToString("HH:mm"));
            // The same input again: the row version is stale.
            var stale = await scope.Shifts.SaveProgramsAsync(input);
            Assert.Equal(ServiceErrorKind.Conflict, stale.Result.ErrorKind);
        }

        // ------------------------------------------------------------------ levels

        private static async Task<List<int>> LevelsAsync(UserScope scope, int from, int to)
        {
            var cycle = await Ok(scope.Cycles.CreateAsync(new EducationCycleInput { Code = TestData.Unique("C")[..8], Name = TestData.Unique("Ciclu"), GradeFrom = from, GradeTo = to, Color = "#DCE8FB" }));
            return await scope.Db.GradeLevels.Where(l => l.EducationCycleId == cycle).OrderBy(l => l.GradeNumber).Select(l => l.Id).ToListAsync();
        }

        [Fact]
        public async Task A_level_has_one_default_shift_per_year_and_a_used_shift_is_not_deleted()
        {
            await using var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var year = await YearAsync(sp, school, NextYear());
            await using var scope = await As(sp, school, school.Admin);
            var levels = await LevelsAsync(scope, 5, 8);
            var dim = await Ok(scope.Shifts.CreateAsync(year, Morning()));
            var amz = await Ok(scope.Shifts.CreateAsync(year, Shift("AMZ", "După-amiază", 13)));

            await Ok(scope.Shifts.SaveLevelsAsync(new LevelShiftsSaveInput
            {
                SchoolYearId = year,
                Rows = { new() { GradeLevelId = levels[0], ShiftId = dim }, new() { GradeLevelId = levels[1], ShiftId = amz }, new() { GradeLevelId = levels[2], ShiftId = dim } }
            }));
            var matrix = await Ok(scope.Shifts.GetLevelMatrixAsync(year));
            Assert.Equal(1, matrix.Unassigned);
            Assert.Equal(dim, (await scope.Shifts.GetDefaultShiftAsync(levels[0], year))!.Id);

            // Moving a level to another shift replaces its default shift.
            await Ok(scope.Shifts.SaveLevelsAsync(new LevelShiftsSaveInput { SchoolYearId = year, Rows = { new() { GradeLevelId = levels[0], ShiftId = amz } } }));
            Assert.Equal(amz, (await scope.Shifts.GetDefaultShiftAsync(levels[0], year))!.Id);
            Assert.False((await scope.Shifts.SaveLevelsAsync(new LevelShiftsSaveInput
            {
                SchoolYearId = year, Rows = { new() { GradeLevelId = levels[3], ShiftId = dim }, new() { GradeLevelId = levels[3], ShiftId = amz } }
            })).Succeeded);

            // The database keeps one default shift per level and year.
            await using (var db = _db.CreateContext())
            {
                using var platform = db.BeginPlatformScope();
                db.ShiftGradeLevels.Add(new ShiftGradeLevel { ShiftId = dim, GradeLevelId = levels[0], SchoolYearId = year, InstitutionId = school.InstitutionId, CreatedAt = DateTime.UtcNow });
                await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            }

            var delete = await scope.Shifts.DeleteAsync(amz);
            Assert.Equal(ServiceErrorKind.Conflict, delete.ErrorKind);
            await Ok(scope.Shifts.SaveLevelsAsync(new LevelShiftsSaveInput { SchoolYearId = year, Rows = { new() { GradeLevelId = levels[0], ShiftId = null }, new() { GradeLevelId = levels[1], ShiftId = null } } }));
            await Ok(scope.Shifts.DeleteAsync(amz));
            Assert.Equal(0, await scope.Db.TimeSlots.CountAsync(t => t.ShiftId == amz));

            // An inactive shift cannot become a default shift.
            await Ok(scope.Shifts.SetActiveAsync(dim, false));
            Assert.False((await scope.Shifts.SaveLevelsAsync(new LevelShiftsSaveInput { SchoolYearId = year, Rows = { new() { GradeLevelId = levels[3], ShiftId = dim } } })).Succeeded);
        }

        // ------------------------------------------------------------------ duplicate, copy

        [Fact]
        public async Task Duplicate_copies_the_configuration_breaks_slots_and_custom_days_but_not_the_levels()
        {
            await using var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var year = await YearAsync(sp, school, NextYear());
            await using var scope = await As(sp, school, school.Manager);
            var levels = await LevelsAsync(scope, 9, 10);
            var id = await Ok(scope.Shifts.CreateAsync(year, Morning()));
            var shift = await Ok(scope.Shifts.GetAsync(id));
            var friday = TimeSlotMath.Generate(Params(8 * 60, 45, 5, 6)).Slots;
            await Ok(Task.FromResult(scope.Shifts.SaveProgramsAsync(new ShiftProgramsSaveInput
            {
                SchoolYearId = year, Shifts = { Programs(shift, (null, TimeSlotGenerationServiceStandard(shift)), (5, friday)) }
            }).Result.Result));
            await Ok(scope.Shifts.SaveLevelsAsync(new LevelShiftsSaveInput { SchoolYearId = year, Rows = { new() { GradeLevelId = levels[0], ShiftId = id } } }));

            var copy = await Ok(scope.Shifts.CreateAsync(year, Shift("DIM2", "Dimineață 2", specials: (3, 20)), id));
            var dup = await Ok(scope.Shifts.GetAsync(copy));
            Assert.NotEqual(id, dup.Id);
            Assert.Equal(Times(shift.TimeSlots.Where(t => t.DayOfWeek == null)), Times(dup.TimeSlots.Where(t => t.DayOfWeek == null)));
            Assert.Equal(Times(friday), Times(dup.TimeSlots.Where(t => t.DayOfWeek == 5)));
            Assert.Single(dup.Breaks);
            Assert.Empty(dup.GradeLevels);
        }

        private static IReadOnlyList<SlotTime> TimeSlotGenerationServiceStandard(Shift shift) =>
            shift.TimeSlots.Where(t => t.DayOfWeek == null).OrderBy(t => t.LessonNo)
                .Select(t => new SlotTime(t.LessonNo, TimeSlotMath.Minutes(t.StartTime), TimeSlotMath.Minutes(t.EndTime), t.IsManuallyEdited)).ToList();

        [Fact]
        public async Task Copy_from_the_previous_year_previews_skips_existing_shifts_and_overwrites_only_when_confirmed()
        {
            await using var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var start = NextYear();
            var previous = await YearAsync(sp, school, start, saturday: true);
            var target = await YearAsync(sp, school, start + 1);
            await using var scope = await As(sp, school, school.Manager);
            var levels = await LevelsAsync(scope, 5, 6);
            var dim = await Ok(scope.Shifts.CreateAsync(previous, Morning()));
            var amz = await Ok(scope.Shifts.CreateAsync(previous, Shift("AMZ", "După-amiază", 13)));
            var shift = await Ok(scope.Shifts.GetAsync(dim));
            // Custom Friday and Saturday (Saturday is not a working day of the target year).
            var shortDay = TimeSlotMath.Generate(Params(8 * 60, 45, 5, 6)).Slots;
            await Ok(Task.FromResult(scope.Shifts.SaveProgramsAsync(new ShiftProgramsSaveInput
            {
                SchoolYearId = previous, Shifts = { Programs(shift, (null, TimeSlotGenerationServiceStandard(shift)), (5, shortDay), (6, shortDay)) }
            }).Result.Result));
            await Ok(scope.Shifts.SaveLevelsAsync(new LevelShiftsSaveInput { SchoolYearId = previous, Rows = { new() { GradeLevelId = levels[0], ShiftId = dim }, new() { GradeLevelId = levels[1], ShiftId = amz } } }));
            // The target already has its own AMZ.
            await Ok(scope.Shifts.CreateAsync(target, Shift("AMZ", "După-amiază", 12, 30)));

            var preview = await Ok(scope.ShiftCopy.PreviewAsync(target, null));
            Assert.Equal(previous, preview.Source!.Id);
            var dimRow = preview.Rows.Single(r => r.Code == "DIM");
            Assert.Equal(ShiftCopyState.New, dimRow.State);
            Assert.Equal(new[] { 5, 6 }, dimRow.CustomDays);
            Assert.Equal(new[] { 6 }, dimRow.DroppedDays);
            Assert.Equal(ShiftCopyState.Exists, preview.Rows.Single(r => r.Code == "AMZ").State);

            var outcome = await Ok(scope.ShiftCopy.ApplyAsync(target, new ShiftCopyInput { SourceYearId = previous, Selected = { dim, amz } }));
            Assert.Equal((1, 0, 1, 1), (outcome.Created, outcome.Overwritten, outcome.Skipped, outcome.LevelsAssigned));
            var copied = (await Ok(scope.Shifts.ListAsync(target))).Single(c => c.Code == "DIM");
            Assert.Equal(new[] { 5 }, copied.CustomDays.Select(d => d.Day));
            Assert.Equal(20, Assert.Single(copied.Breaks).DurationMinutes);
            Assert.Equal(7, copied.Standard.Count);
            Assert.Equal(copied.Id, (await scope.Shifts.GetDefaultShiftAsync(levels[0], target))!.Id);
            Assert.Null(await scope.Shifts.GetDefaultShiftAsync(levels[1], target));

            // Again: nothing is duplicated. Overwriting needs the confirmation.
            var again = await Ok(scope.ShiftCopy.ApplyAsync(target, new ShiftCopyInput { SourceYearId = previous, Selected = { dim, amz } }));
            Assert.Equal((0, 0, 2), (again.Created, again.Overwritten, again.Skipped));
            Assert.Equal(2, (await Ok(scope.Shifts.ListAsync(target))).Count);
            Assert.Equal("ConfirmOverwrite", (await scope.ShiftCopy.ApplyAsync(target, new ShiftCopyInput { SourceYearId = previous, Selected = { amz }, Overwrite = true })).Field);
            var replaced = await Ok(scope.ShiftCopy.ApplyAsync(target, new ShiftCopyInput { SourceYearId = previous, Selected = { amz }, Overwrite = true, ConfirmOverwrite = true }));
            Assert.Equal(1, replaced.Overwritten);
            var amzTarget = (await Ok(scope.Shifts.ListAsync(target))).Single(c => c.Code == "AMZ");
            Assert.Equal(13 * 60, amzTarget.Totals.Start);
            Assert.Equal(amzTarget.Id, (await scope.Shifts.GetDefaultShiftAsync(levels[1], target))!.Id);
        }

        // ------------------------------------------------------------------ rights, closed years, isolation

        [Fact]
        public async Task Rights_closed_years_and_institution_isolation()
        {
            await using var sp = _db.BuildServices();
            var school = await SchoolAsync(sp);
            var other = await SchoolAsync(sp);
            var year = await YearAsync(sp, school, NextYear());
            var closed = await YearAsync(sp, school, NextYear());
            var otherYear = await YearAsync(sp, other, NextYear());
            int id, closedShift, otherShift, otherLevel;
            await using (var admin = await As(sp, school, school.Admin))
            {
                id = await Ok(admin.Shifts.CreateAsync(year, Morning()));
                closedShift = await Ok(admin.Shifts.CreateAsync(closed, Morning()));
            }
            await using (var foreign = await As(sp, other, other.Manager))
            {
                otherShift = await Ok(foreign.Shifts.CreateAsync(otherYear, Morning()));
                otherLevel = (await LevelsAsync(foreign, 9, 9))[0];
            }
            await CloseYearAsync(closed);

            foreach (var user in new[] { school.Director, school.Secretariat, school.Viewer })
            {
                await using var scope = await As(sp, school, user);
                Assert.True(scope.Shifts.Permissions.CanView);
                Assert.False(scope.Shifts.Permissions.CanManage);
                Assert.Single(await Ok(scope.Shifts.ListAsync(year)));
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Shifts.CreateAsync(year, Shift("X", "X"))).ErrorKind);
                Assert.Equal(ServiceErrorKind.Forbidden, (await scope.Shifts.DeleteAsync(id)).ErrorKind);
                Assert.False((await Ok(scope.Shifts.GetLevelMatrixAsync(year))).CanEdit);
            }

            await using (var manager = await As(sp, school, school.Manager))
            {
                // Closed year: read only.
                Assert.Equal(ServiceErrorKind.Conflict, (await manager.Shifts.CreateAsync(closed, Shift("AMZ", "După-amiază", 13))).ErrorKind);
                Assert.Equal(ServiceErrorKind.Conflict, (await manager.Shifts.SetActiveAsync(closedShift, false)).ErrorKind);
                Assert.Equal(ServiceErrorKind.Conflict, (await manager.Shifts.RegenerateAsync(closedShift, RegenerationMode.Full, false, null)).ErrorKind);
                Assert.False((await Ok(manager.Shifts.GetLevelMatrixAsync(closed))).CanEdit);

                // The shifts and levels of another institution are invisible and cannot be used.
                Assert.Equal(ServiceErrorKind.NotFound, (await manager.Shifts.GetAsync(otherShift)).ErrorKind);
                Assert.Empty(await Ok(manager.Shifts.ListAsync(otherYear)));
                Assert.Equal(ServiceErrorKind.NotFound, (await manager.Shifts.DeleteAsync(otherShift)).ErrorKind);
                Assert.Equal(ServiceErrorKind.NotFound, (await manager.Shifts.SaveLevelsAsync(new LevelShiftsSaveInput
                {
                    SchoolYearId = year, Rows = { new() { GradeLevelId = otherLevel, ShiftId = id } }
                })).ErrorKind);
                Assert.Equal(ServiceErrorKind.NotFound, (await manager.Shifts.CreateAsync(otherYear, Shift("Z", "Z"))).ErrorKind);
                var foreignSave = await manager.Shifts.SaveProgramsAsync(new ShiftProgramsSaveInput
                {
                    SchoolYearId = otherYear,
                    Shifts = { new ShiftProgramsInput { Id = otherShift, StartMinute = 480, LessonMinutes = 50, BreakMinutes = 10, LessonCount = 1, Programs = { new ProgramInput { Slots = { new SlotInput { LessonNo = 1, Start = 480, End = 530 } } } } } }
                });
                Assert.Equal(ServiceErrorKind.NotFound, foreignSave.Result.ErrorKind);
            }
            await using (var foreign = await As(sp, other, other.Manager))
                Assert.Equal(8 * 60, TimeSlotMath.Minutes((await Ok(foreign.Shifts.GetAsync(otherShift))).StartTime));
        }
    }
}
