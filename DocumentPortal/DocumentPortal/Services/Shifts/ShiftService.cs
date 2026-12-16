using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Data.Configurations.Shifts;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Models.Shifts;
using DocumentPortal.Services.Subjects;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Shifts;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Shifts
{
    public sealed record ShiftYear(int Id, string Name, SchoolYearStatus Status, byte WorkingDaysMask)
    {
        public bool IsClosed => Status == SchoolYearStatus.Closed;

        /// <summary>Working days of the year, 1 = Monday ... 7 = Sunday.</summary>
        public IReadOnlyList<int> WorkingDays => Enumerable.Range(1, 7).Where(d => (WorkingDaysMask & (1 << (d - 1))) != 0).ToList();

        public bool IsWorkingDay(int day) => day is >= 1 and <= 7 && (WorkingDaysMask & (1 << (day - 1))) != 0;
    }

    public sealed record ShiftBreakView(int AfterLessonNo, int DurationMinutes, string? Name);

    public sealed record CustomDayView(int Day, IReadOnlyList<SlotTime> Slots, ProgramTotals Totals);

    /// <summary>Card of a shift (tab Shifts).</summary>
    public sealed record ShiftCard(
        int Id, string Code, string Name, string Color, bool IsActive, string? Notes, int DisplayOrder,
        int StartMinute, int LessonMinutes, int BreakMinutes, int LessonCount, IReadOnlyList<ShiftBreakView> Breaks,
        IReadOnlyList<SlotTime> Standard, ProgramTotals Totals, IReadOnlyList<CustomDayView> CustomDays,
        IReadOnlyList<string> Levels, string RowVersion)
    {
        /// <summary>Classes of the year that use the shift (they block the deletion).</summary>
        public int ClassCount { get; init; }
        public bool CanDelete => Levels.Count == 0 && ClassCount == 0;
        public bool IsSpecialBreak(int afterLessonNo) => Breaks.Any(b => b.AfterLessonNo == afterLessonNo);
    }

    /// <summary>A problem of the interactive editor, for a shift, a program (null = standard) and possibly a lesson.</summary>
    public sealed record ShiftProblem(int ShiftId, int? Day, int? LessonNo, string MessageKey, object[] Args);

    public sealed record ProgramsSaveResult(ServiceResult Result, IReadOnlyList<ShiftProblem> Problems)
    {
        public bool Succeeded => Result.Succeeded;
    }

    public sealed record RegenerationPreview(ShiftCard Shift, RegenerationMode Mode, RegenerationPlan Plan,
        IReadOnlyList<SlotProblem> Problems, IReadOnlyList<int> CustomDays);

    // ---- Default shift of the levels ----

    public sealed record LevelMatrixShift(int Id, string Code, string Name, string Color, bool IsActive, int StartMinute, int? EndMinute);
    public sealed record LevelMatrixLevel(int Id, string Name, string ShortName, int? ShiftId);
    public sealed record LevelMatrixCycle(int Id, string Name, string Color, IReadOnlyList<LevelMatrixLevel> Levels);
    public sealed record LevelMatrix(IReadOnlyList<LevelMatrixShift> Shifts, IReadOnlyList<LevelMatrixCycle> Cycles, bool CanEdit)
    {
        public int Unassigned => Cycles.Sum(c => c.Levels.Count(l => l.ShiftId == null));
    }

    public interface IShiftService
    {
        ShiftPermissions Permissions { get; }
        Task<ShiftYear?> GetYearAsync(int? yearId);
        Task<ServiceResult<IReadOnlyList<ShiftCard>>> ListAsync(int yearId);
        /// <summary>Shift with its special breaks and every time slot.</summary>
        Task<ServiceResult<Shift>> GetAsync(int id);
        Task<string> SuggestColorAsync(int yearId);
        /// <summary>
        /// Adds a shift and generates its standard slots. With <paramref name="sourceId"/> (duplicate), the slots and the
        /// custom days of the source are copied (the standard ones regenerated if the parameters differ); levels are not copied.
        /// </summary>
        Task<ServiceResult<int>> CreateAsync(int yearId, ShiftInput input, int? sourceId = null);
        /// <summary>Saves the parameters and regenerates the standard slots as chosen in the input.</summary>
        Task<ServiceResult> UpdateAsync(int id, ShiftInput input, byte[]? rowVersion);
        Task<ServiceResult<RegenerationPreview>> PreviewRegenerationAsync(int id, RegenerationMode mode);
        Task<ServiceResult> RegenerateAsync(int id, RegenerationMode mode, bool resetCustomDays, byte[]? rowVersion);
        Task<ServiceResult> SetActiveAsync(int id, bool isActive);
        /// <summary>Deleted with its breaks and slots, only while no level uses it as default shift.</summary>
        Task<ServiceResult> DeleteAsync(int id);
        /// <summary>Saves the programs edited in the timeline (all the changed shifts in one transaction).</summary>
        Task<ProgramsSaveResult> SaveProgramsAsync(ShiftProgramsSaveInput input);

        /// <summary>Effective active slots of a shift on a day (1 = Monday ... 7 = Sunday): the custom program, else the standard one.</summary>
        Task<IReadOnlyList<SlotTime>> GetEffectiveSlotsAsync(int shiftId, int dayOfWeek);
        /// <summary>Default shift of a level in a school year, or null.</summary>
        Task<Shift?> GetDefaultShiftAsync(int gradeLevelId, int schoolYearId);

        Task<ServiceResult<LevelMatrix>> GetLevelMatrixAsync(int yearId);
        /// <summary>Saves the default shifts; returns the number of classes moved with their level (inherited shift).</summary>
        Task<ServiceResult<int>> SaveLevelsAsync(LevelShiftsSaveInput input);
    }

    public class ShiftService : IShiftService
    {
        public const string ClosedYear = "The school year {0} is closed: its shifts are read only.";

        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;
        private readonly ITimeSlotGenerationService _generation;
        private readonly ITimeSlotValidationService _validation;

        public ShiftService(ApplicationDbContext db, ITenantContext tenant, ITimeSlotGenerationService generation, ITimeSlotValidationService validation)
        {
            _db = db;
            _tenant = tenant;
            _generation = generation;
            _validation = validation;
        }

        public ShiftPermissions Permissions => ShiftPermissions.For(_tenant);
        private int InstitutionId => _tenant.InstitutionId!.Value;

        public async Task<ShiftYear?> GetYearAsync(int? yearId)
        {
            if (yearId == null || _tenant.InstitutionId == null) return null;
            return await _db.SchoolYears.AsNoTracking().Where(y => y.Id == yearId)
                .Select(y => new ShiftYear(y.Id, y.Name, y.Status, y.WorkingDaysMask)).FirstOrDefaultAsync();
        }

        private static ServiceResult Closed(ShiftYear year) => ServiceResult.Fail(ServiceErrorKind.Conflict, new ServiceMessage(ClosedYear, year.Name));

        // ---- Reading ----

        public async Task<ServiceResult<IReadOnlyList<ShiftCard>>> ListAsync(int yearId)
        {
            if (!Permissions.CanView) return ServiceResult<IReadOnlyList<ShiftCard>>.Forbidden();
            var shifts = await _db.Shifts.AsNoTracking().Where(s => s.SchoolYearId == yearId)
                .Include(s => s.Breaks).Include(s => s.TimeSlots)
                .Include(s => s.GradeLevels).ThenInclude(g => g.GradeLevel)
                .AsSplitQuery().ToListAsync();
            var classCounts = await _db.StudentClasses.Where(c => c.SchoolYearId == yearId)
                .GroupBy(c => c.ShiftId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
            var cards = shifts.Select(ToCard).Select(c => c with { ClassCount = classCounts.GetValueOrDefault(c.Id) })
                .OrderBy(c => c.Totals.Start ?? c.StartMinute).ThenBy(c => c.DisplayOrder).ThenBy(c => c.Name).ToList();
            return ServiceResult<IReadOnlyList<ShiftCard>>.Ok(cards);
        }

        internal static ShiftCard ToCard(Shift s)
        {
            var standard = TimeSlotGenerationService.Standard(s).Where(_ => true).ToList();
            var days = s.TimeSlots.Where(t => t.DayOfWeek != null).Select(t => (int)t.DayOfWeek!.Value).Distinct().OrderBy(d => d)
                .Select(d =>
                {
                    var slots = TimeSlotGenerationService.Program(s, d);
                    return new CustomDayView(d, slots, TimeSlotMath.Totals(slots));
                }).ToList();
            var levels = s.GradeLevels.Where(g => g.GradeLevel != null)
                .OrderBy(g => g.GradeLevel!.GradeNumber).ThenBy(g => g.GradeLevel!.DisplayOrder)
                .Select(g => g.GradeLevel!.ShortName).ToList();
            return new ShiftCard(s.Id, s.Code, s.Name, s.Color, s.IsActive, s.Notes, s.DisplayOrder,
                TimeSlotMath.Minutes(s.StartTime), s.LessonDurationMinutes, s.BreakDurationMinutes, s.MaxLessonsPerDay,
                s.Breaks.OrderBy(b => b.AfterLessonNo).Select(b => new ShiftBreakView(b.AfterLessonNo, b.DurationMinutes, b.Name)).ToList(),
                standard, TimeSlotMath.Totals(standard), days, levels, Convert.ToBase64String(s.RowVersion));
        }

        public async Task<ServiceResult<Shift>> GetAsync(int id)
        {
            if (!Permissions.CanView) return ServiceResult<Shift>.Forbidden();
            var shift = await _db.Shifts.AsNoTracking().Include(s => s.Breaks).Include(s => s.TimeSlots)
                .Include(s => s.GradeLevels).ThenInclude(g => g.GradeLevel)
                .AsSplitQuery().FirstOrDefaultAsync(s => s.Id == id);
            return shift == null ? ServiceResult<Shift>.NotFound() : ServiceResult<Shift>.Ok(shift);
        }

        public async Task<string> SuggestColorAsync(int yearId)
        {
            var used = await _db.Shifts.AsNoTracking().Where(s => s.SchoolYearId == yearId).Select(s => s.Color).ToListAsync();
            return SubjectService.Palette.FirstOrDefault(c => !used.Contains(c, StringComparer.OrdinalIgnoreCase))
                   ?? SubjectService.Palette[used.Count % SubjectService.Palette.Count];
        }

        public async Task<IReadOnlyList<SlotTime>> GetEffectiveSlotsAsync(int shiftId, int dayOfWeek)
        {
            var slots = await _db.TimeSlots.AsNoTracking()
                .Where(t => t.ShiftId == shiftId && t.IsActive && (t.DayOfWeek == dayOfWeek || t.DayOfWeek == null)).ToListAsync();
            var day = slots.Where(t => t.DayOfWeek == dayOfWeek).ToList();
            return (day.Count > 0 ? day : slots.Where(t => t.DayOfWeek == null)).OrderBy(t => t.LessonNo)
                .Select(TimeSlotGenerationService.ToSlot).ToList();
        }

        public Task<Shift?> GetDefaultShiftAsync(int gradeLevelId, int schoolYearId) =>
            _db.ShiftGradeLevels.AsNoTracking().Where(g => g.GradeLevelId == gradeLevelId && g.SchoolYearId == schoolYearId)
                .Select(g => g.Shift).FirstOrDefaultAsync();

        // ---- Shift dialog ----

        private ServiceResult? CheckParams(ShiftInput input)
        {
            var problem = _validation.ValidateParams(input);
            return problem == null ? null : Fail(problem.Value.Field, problem.Value.MessageKey, problem.Value.Args);
        }

        private static ServiceResult Fail(string? field, string key, object[] args) =>
            ServiceResult.Fail(ServiceErrorKind.Validation, new ServiceMessage(key, args), field);

        private async Task<ServiceResult?> CheckUniqueAsync(int yearId, ShiftInput input, int? exceptId)
        {
            if (await _db.Shifts.AnyAsync(s => s.SchoolYearId == yearId && s.Id != exceptId && s.Code == input.Code))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "Another shift of the school year already has this code.", nameof(ShiftInput.Code));
            if (await _db.Shifts.AnyAsync(s => s.SchoolYearId == yearId && s.Id != exceptId && s.Name == input.Name))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "Another shift of the school year already has this name.", nameof(ShiftInput.Name));
            return null;
        }

        private static ServiceResult<T> Typed<T>(ServiceResult r) => ServiceResult<T>.From(r);

        /// <summary>The slots cannot be generated: every incompatible slot is listed.</summary>
        internal static ServiceResult GenerationFailure(IReadOnlyList<SlotProblem> problems) =>
            ServiceResult.Fail(ServiceErrorKind.Validation,
                new ServiceMessage("The slots cannot be generated: {0} incompatible interval(s). Change the manually edited lessons or regenerate everything.", problems.Count),
                null, problems.Select(p => new ServiceMessage(p.MessageKey, p.Args)).ToList());

        public async Task<ServiceResult<int>> CreateAsync(int yearId, ShiftInput input, int? sourceId = null)
        {
            if (!Permissions.CanManage) return ServiceResult<int>.Forbidden();
            input.Normalize();
            var year = await GetYearAsync(yearId);
            if (year == null) return ServiceResult<int>.NotFound();
            if (year.IsClosed) return Typed<int>(Closed(year));
            var invalid = CheckParams(input);
            if (invalid != null) return Typed<int>(invalid);

            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var unique = await CheckUniqueAsync(yearId, input, null);
                if (unique != null) return Typed<int>(unique);
                Shift? source = null;
                if (sourceId != null)
                {
                    source = await _db.Shifts.AsNoTracking().Include(s => s.Breaks).Include(s => s.TimeSlots).AsSplitQuery()
                        .FirstOrDefaultAsync(s => s.Id == sourceId);
                    if (source == null) return ServiceResult<int>.NotFound();
                }
                var now = DateTime.UtcNow;
                var shift = new Shift
                {
                    InstitutionId = InstitutionId, SchoolYearId = yearId, CreatedAt = now, CreatedByUserId = _tenant.UserId,
                    DisplayOrder = input.DisplayOrder ?? await NextOrderAsync(yearId)
                };
                SetParams(shift, input);
                var newParams = _generation.Params(input);
                IReadOnlyDictionary<int, Interval>? fixedSlots = null;
                if (source != null)
                {
                    // Duplicate: same custom days, standard slots regenerated keeping the source's manual changes.
                    fixedSlots = TimeSlotMath.FixedPoints(_generation.StandardParams(source), TimeSlotGenerationService.Standard(source));
                    foreach (var t in source.TimeSlots.Where(t => t.DayOfWeek != null))
                        shift.TimeSlots.Add(NewSlot(t.DayOfWeek, TimeSlotGenerationService.ToSlot(t), now));
                }
                var result = _generation.Generate(newParams, fixedSlots);
                if (!result.Succeeded) return Typed<int>(GenerationFailure(_validation.Describe(result)));
                foreach (var s in result.Slots) shift.TimeSlots.Add(NewSlot(null, s, now));
                foreach (var b in input.SpecialBreaks)
                    shift.Breaks.Add(new ShiftBreak { InstitutionId = InstitutionId, AfterLessonNo = (byte)b.AfterLessonNo!.Value, DurationMinutes = (byte)b.DurationMinutes!.Value, Name = b.Name });
                _db.Shifts.Add(shift);
                await _db.SaveChangesAsync();
                return ServiceResult<int>.Ok(shift.Id);
            }, InstitutionTx.Conflict<int>);
        }

        private async Task<int> NextOrderAsync(int yearId)
        {
            var max = await _db.Shifts.Where(s => s.SchoolYearId == yearId).MaxAsync(s => (int?)s.DisplayOrder) ?? 0;
            return Math.Min(ShiftLimits.MaxDisplayOrder, max + 10);
        }

        private void SetParams(Shift shift, ShiftInput input)
        {
            shift.Code = input.Code;
            shift.Name = input.Name;
            shift.Color = input.Color;
            shift.StartTime = input.StartTime!.Value;
            shift.LessonDurationMinutes = (byte)input.LessonDurationMinutes!.Value;
            shift.BreakDurationMinutes = (byte)input.BreakDurationMinutes!.Value;
            shift.MaxLessonsPerDay = (byte)input.MaxLessonsPerDay!.Value;
            shift.Notes = input.Notes;
            if (input.DisplayOrder != null) shift.DisplayOrder = input.DisplayOrder.Value;
        }

        private TimeSlot NewSlot(byte? day, SlotTime s, DateTime now) => new()
        {
            InstitutionId = InstitutionId, DayOfWeek = day, LessonNo = (byte)s.LessonNo,
            StartTime = TimeSlotMath.Time(s.Start), EndTime = TimeSlotMath.Time(s.End), IsManuallyEdited = s.IsManual,
            IsActive = true, CreatedAt = now, CreatedByUserId = _tenant.UserId
        };

        private async Task<(Shift? Shift, ShiftYear? Year, ServiceResult? Error)> LoadForWriteAsync(int id, byte[]? rowVersion)
        {
            var shift = await _db.Shifts.Include(s => s.Breaks).Include(s => s.TimeSlots).AsSplitQuery().FirstOrDefaultAsync(s => s.Id == id);
            if (shift == null) return (null, null, ServiceResult.NotFound());
            var year = await GetYearAsync(shift.SchoolYearId);
            if (year!.IsClosed) return (null, null, Closed(year));
            if (rowVersion != null && !rowVersion.SequenceEqual(shift.RowVersion)) return (null, null, InstitutionTx.Conflict());
            return (shift, year, null);
        }

        public async Task<ServiceResult> UpdateAsync(int id, ShiftInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            input.Normalize();
            var invalid = CheckParams(input);
            if (invalid != null) return invalid;
            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var (shift, _, error) = await LoadForWriteAsync(id, rowVersion);
                if (error != null) return error;
                var unique = await CheckUniqueAsync(shift!.SchoolYearId, input, id);
                if (unique != null) return unique;
                var failure = ApplyStandard(shift, _generation.Params(input), input.RegenerationMode, input.ResetCustomDays,
                    input.SpecialBreaks.ToDictionary(b => b.AfterLessonNo!.Value, b => b.Name));
                if (failure != null) return failure;
                SetParams(shift, input);
                Touch(shift);
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        private void Touch(Shift shift)
        {
            shift.UpdatedAt = DateTime.UtcNow;
            shift.UpdatedByUserId = _tenant.UserId;
        }

        /// <summary>
        /// Regenerates the standard program of a tracked shift (with slots and breaks) for new parameters and stores the
        /// parameters of the program (start, durations, count, special breaks). The custom days are kept unless reset.
        /// </summary>
        private ServiceResult? ApplyStandard(Shift shift, ProgramParams p, RegenerationMode mode, bool resetDays, IReadOnlyDictionary<int, string?> breakNames)
        {
            var plan = _generation.PlanStandard(shift, p, mode);
            if (!plan.Result.Succeeded) return GenerationFailure(_validation.Describe(plan.Result));
            var now = DateTime.UtcNow;
            shift.StartTime = TimeSlotMath.Time(p.StartMinute);
            shift.LessonDurationMinutes = (byte)p.LessonMinutes;
            shift.BreakDurationMinutes = (byte)p.BreakMinutes;
            shift.MaxLessonsPerDay = (byte)p.LessonCount;
            SyncBreaks(shift, p.SpecialBreaks, breakNames);
            SyncSlots(shift, null, plan.Result.Slots, now);
            if (resetDays) _db.TimeSlots.RemoveRange(shift.TimeSlots.Where(t => t.DayOfWeek != null).ToList());
            return null;
        }

        private void SyncBreaks(Shift shift, IReadOnlyDictionary<int, int> specials, IReadOnlyDictionary<int, string?> names)
        {
            foreach (var b in shift.Breaks.Where(b => !specials.ContainsKey(b.AfterLessonNo)).ToList()) _db.ShiftBreaks.Remove(b);
            foreach (var (after, duration) in specials)
            {
                var b = shift.Breaks.FirstOrDefault(x => x.AfterLessonNo == after);
                if (b == null) shift.Breaks.Add(b = new ShiftBreak { InstitutionId = InstitutionId, AfterLessonNo = (byte)after });
                b.DurationMinutes = (byte)duration;
                b.Name = names.TryGetValue(after, out var name) ? name : b.Name;
            }
        }

        /// <summary>Replaces the slots of a program, keeping the ids of the lessons that still exist.</summary>
        private void SyncSlots(Shift shift, int? day, IReadOnlyList<SlotTime> slots, DateTime now)
        {
            var existing = shift.TimeSlots.Where(t => t.DayOfWeek == day).ToList();
            foreach (var t in existing.Where(t => slots.All(s => s.LessonNo != t.LessonNo))) _db.TimeSlots.Remove(t);
            foreach (var s in slots)
            {
                var t = existing.FirstOrDefault(x => x.LessonNo == s.LessonNo);
                if (t == null)
                {
                    shift.TimeSlots.Add(NewSlot((byte?)day, s, now));
                    continue;
                }
                var start = TimeSlotMath.Time(s.Start);
                var end = TimeSlotMath.Time(s.End);
                if (t.StartTime == start && t.EndTime == end && t.IsManuallyEdited == s.IsManual) continue;
                t.StartTime = start;
                t.EndTime = end;
                t.IsManuallyEdited = s.IsManual;
                t.UpdatedAt = now;
                t.UpdatedByUserId = _tenant.UserId;
            }
        }

        public async Task<ServiceResult<RegenerationPreview>> PreviewRegenerationAsync(int id, RegenerationMode mode)
        {
            if (!Permissions.CanManage) return ServiceResult<RegenerationPreview>.Forbidden();
            var loaded = await GetAsync(id);
            if (!loaded.Succeeded) return ServiceResult<RegenerationPreview>.From(loaded);
            var shift = loaded.Value!;
            var plan = _generation.PlanStandard(shift, _generation.StandardParams(shift), mode);
            var days = shift.TimeSlots.Where(t => t.DayOfWeek != null).Select(t => (int)t.DayOfWeek!.Value).Distinct().OrderBy(d => d).ToList();
            return ServiceResult<RegenerationPreview>.Ok(new RegenerationPreview(ToCard(shift), mode, plan, _validation.Describe(plan.Result), days));
        }

        public async Task<ServiceResult> RegenerateAsync(int id, RegenerationMode mode, bool resetCustomDays, byte[]? rowVersion)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var (shift, _, error) = await LoadForWriteAsync(id, rowVersion);
                if (error != null) return error;
                var failure = ApplyStandard(shift!, _generation.StandardParams(shift!), mode, resetCustomDays,
                    shift!.Breaks.ToDictionary(b => (int)b.AfterLessonNo, b => b.Name));
                if (failure != null) return failure;
                Touch(shift);
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        public async Task<ServiceResult> SetActiveAsync(int id, bool isActive)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            var shift = await _db.Shifts.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);
            if (shift == null) return ServiceResult.NotFound();
            var year = await GetYearAsync(shift.SchoolYearId);
            if (year!.IsClosed) return Closed(year);
            var now = DateTime.UtcNow;
            var userId = _tenant.UserId;
            await _db.Shifts.Where(s => s.Id == id).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.IsActive, isActive).SetProperty(x => x.UpdatedAt, now).SetProperty(x => x.UpdatedByUserId, userId));
            return ServiceResult.Ok();
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var (shift, _, error) = await LoadForWriteAsync(id, null);
                if (error != null) return error;
                if (await _db.ShiftGradeLevels.AnyAsync(g => g.ShiftId == id))
                    return ServiceResult.Fail(ServiceErrorKind.Conflict, "The shift is the default shift of some levels of study: choose another shift for them first (tab Levels).");
                if (await _db.StudentClasses.AnyAsync(c => c.ShiftId == id))
                    return ServiceResult.Fail(ServiceErrorKind.Conflict, "Some classes use the shift: move them to another shift first (Timetable › Classes and groups).");
                _db.Shifts.Remove(shift!);
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        // ---- Interactive editor ----

        public async Task<ProgramsSaveResult> SaveProgramsAsync(ShiftProgramsSaveInput input)
        {
            static ProgramsSaveResult Failed(ServiceResult r, IReadOnlyList<ShiftProblem>? p = null) => new(r, p ?? Array.Empty<ShiftProblem>());
            if (!Permissions.CanManage) return Failed(ServiceResult.Forbidden());
            var year = await GetYearAsync(input.SchoolYearId);
            if (year == null) return Failed(ServiceResult.NotFound());
            if (year.IsClosed) return Failed(Closed(year));
            if (input.Shifts.Count == 0) return Failed(ServiceResult.Ok());

            // 1. Every program is checked before anything is written.
            var problems = new List<ShiftProblem>();
            var programs = new Dictionary<int, (ProgramParams Params, Dictionary<int, string?> Names, List<(int? Day, List<SlotTime> Slots)> Programs)>();
            foreach (var s in input.Shifts)
            {
                var specials = s.SpecialBreaks.Where(b => b.AfterLessonNo != null && b.DurationMinutes != null).ToList();
                if (specials.GroupBy(b => b.AfterLessonNo).Any(g => g.Count() > 1))
                {
                    problems.Add(new ShiftProblem(s.Id, null, null, "Two special breaks follow the same lesson ({0}).",
                        new object[] { specials.GroupBy(b => b.AfterLessonNo).First(g => g.Count() > 1).Key! }));
                    continue;
                }
                var p = new ProgramParams(s.StartMinute, s.LessonMinutes, s.BreakMinutes, s.LessonCount,
                    specials.ToDictionary(b => b.AfterLessonNo!.Value, b => b.DurationMinutes!.Value));
                var invalid = _validation.ValidateParams(p);
                if (invalid != null) problems.Add(new ShiftProblem(s.Id, null, null, invalid.Value.MessageKey, invalid.Value.Args));
                var list = new List<(int? Day, List<SlotTime> Slots)>();
                if (s.Programs.Count(x => x.Day == null) != 1 || s.Programs.GroupBy(x => x.Day).Any(g => g.Count() > 1))
                {
                    problems.Add(new ShiftProblem(s.Id, null, null, "The programs of the shift are not complete. Reload the page and try again.", Array.Empty<object>()));
                    continue;
                }
                foreach (var program in s.Programs)
                {
                    if (program.Day != null && !year.IsWorkingDay(program.Day.Value))
                    {
                        problems.Add(new ShiftProblem(s.Id, program.Day, null, "The day is not a working day of the school year.", Array.Empty<object>()));
                        continue;
                    }
                    var slots = program.Slots.Select(x => new SlotTime(x.LessonNo, x.Start, x.End, x.Manual)).OrderBy(x => x.LessonNo).ToList();
                    problems.AddRange(_validation.ValidateProgram(slots).Select(x => new ShiftProblem(s.Id, program.Day, x.LessonNo, x.MessageKey, x.Args)));
                    if (program.Day == null && slots.Count != s.LessonCount)
                        problems.Add(new ShiftProblem(s.Id, null, null, "The number of lessons does not match the slots of the standard program.", Array.Empty<object>()));
                    // Manual marks: the ones sent, plus every slot that the parameters would place elsewhere.
                    var reference = program.Day == null ? p : TimeSlotMath.Derive(slots, p);
                    var fixedPoints = TimeSlotMath.FixedPoints(reference, slots);
                    list.Add((program.Day, slots.Select(x => x with { IsManual = fixedPoints.ContainsKey(x.LessonNo) }).ToList()));
                }
                programs[s.Id] = (p, specials.ToDictionary(b => b.AfterLessonNo!.Value, b => b.Name), list);
            }
            if (problems.Count > 0)
                return Failed(ServiceResult.Fail(ServiceErrorKind.Validation, "The changes were not saved: correct the problems listed below."), problems);

            // 2. All the shifts are written together.
            var result = await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var ids = input.Shifts.Select(s => s.Id).ToList();
                var shifts = await _db.Shifts.Include(s => s.Breaks).Include(s => s.TimeSlots).AsSplitQuery()
                    .Where(s => ids.Contains(s.Id) && s.SchoolYearId == year.Id).ToListAsync();
                if (shifts.Count != ids.Distinct().Count()) return ServiceResult.NotFound();
                var now = DateTime.UtcNow;
                foreach (var s in input.Shifts)
                {
                    var shift = shifts.First(x => x.Id == s.Id);
                    var rowVersion = s.RowVersion == null ? null : Convert.FromBase64String(s.RowVersion);
                    if (rowVersion == null || !rowVersion.SequenceEqual(shift.RowVersion)) return InstitutionTx.Conflict();
                    var (p, names, list) = programs[s.Id];
                    shift.StartTime = TimeSlotMath.Time(p.StartMinute);
                    shift.LessonDurationMinutes = (byte)p.LessonMinutes;
                    shift.BreakDurationMinutes = (byte)p.BreakMinutes;
                    shift.MaxLessonsPerDay = (byte)p.LessonCount;
                    SyncBreaks(shift, p.SpecialBreaks, names);
                    foreach (var (day, slots) in list) SyncSlots(shift, day, slots, now);
                    var days = list.Where(x => x.Day != null).Select(x => (byte)x.Day!.Value).ToHashSet();
                    _db.TimeSlots.RemoveRange(shift.TimeSlots.Where(t => t.DayOfWeek != null && !days.Contains(t.DayOfWeek.Value)).ToList());
                    Touch(shift);
                }
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
            return Failed(result);
        }

        // ---- Default shift of the levels ----

        public async Task<ServiceResult<LevelMatrix>> GetLevelMatrixAsync(int yearId)
        {
            if (!Permissions.CanView) return ServiceResult<LevelMatrix>.Forbidden();
            var year = await GetYearAsync(yearId);
            if (year == null) return ServiceResult<LevelMatrix>.NotFound();
            var assigned = await _db.ShiftGradeLevels.AsNoTracking().Where(g => g.SchoolYearId == yearId)
                .ToDictionaryAsync(g => g.GradeLevelId, g => g.ShiftId);
            var shifts = await _db.Shifts.AsNoTracking().Where(s => s.SchoolYearId == yearId).Include(s => s.TimeSlots).ToListAsync();
            var columns = shifts.Where(s => s.IsActive || assigned.ContainsValue(s.Id))
                .Select(s =>
                {
                    var totals = TimeSlotMath.Totals(TimeSlotGenerationService.Standard(s));
                    return new LevelMatrixShift(s.Id, s.Code, s.Name, s.Color, s.IsActive, totals.Start ?? TimeSlotMath.Minutes(s.StartTime), totals.End);
                })
                .OrderBy(s => s.StartMinute).ThenBy(s => s.Name).ToList();
            var cycles = await _db.EducationCycles.AsNoTracking().Where(c => c.IsActive).Include(c => c.GradeLevels)
                .OrderBy(c => c.DisplayOrder).ThenBy(c => c.GradeFrom).ToListAsync();
            var rows = cycles.Select(c => new LevelMatrixCycle(c.Id, c.Name, c.Color,
                    c.GradeLevels.Where(l => l.IsActive).OrderBy(l => l.DisplayOrder).ThenBy(l => l.GradeNumber)
                        .Select(l => new LevelMatrixLevel(l.Id, l.DisplayName, l.ShortName, assigned.TryGetValue(l.Id, out var s) ? s : null)).ToList()))
                .Where(c => c.Levels.Count > 0).ToList();
            return ServiceResult<LevelMatrix>.Ok(new LevelMatrix(columns, rows, Permissions.CanManage && !year.IsClosed));
        }

        public async Task<ServiceResult<int>> SaveLevelsAsync(LevelShiftsSaveInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<int>.Forbidden();
            var year = await GetYearAsync(input.SchoolYearId);
            if (year == null) return ServiceResult<int>.NotFound();
            if (year.IsClosed) return ServiceResult<int>.From(Closed(year));
            if (input.Rows.Count == 0) return ServiceResult<int>.Ok(0);
            if (input.Rows.GroupBy(r => r.GradeLevelId).Any(g => g.Count() > 1))
                return ServiceResult<int>.Fail(ServiceErrorKind.Validation, "A level of study can have only one default shift.");
            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var levelIds = input.Rows.Select(r => r.GradeLevelId).ToList();
                // Institution filter: levels and shifts of another institution are not found.
                var levels = await _db.GradeLevels.Where(l => levelIds.Contains(l.Id)).Select(l => l.Id).ToListAsync();
                if (levels.Count != levelIds.Count) return ServiceResult<int>.NotFound();
                var shiftIds = input.Rows.Where(r => r.ShiftId != null).Select(r => r.ShiftId!.Value).Distinct().ToList();
                var shifts = await _db.Shifts.Where(s => shiftIds.Contains(s.Id) && s.SchoolYearId == year.Id).ToDictionaryAsync(s => s.Id);
                if (shifts.Count != shiftIds.Count) return ServiceResult<int>.NotFound();
                var existing = await _db.ShiftGradeLevels.Where(g => g.SchoolYearId == year.Id && levelIds.Contains(g.GradeLevelId)).ToListAsync();
                var now = DateTime.UtcNow;
                var changed = new List<LevelShiftRowInput>();
                foreach (var row in input.Rows)
                {
                    var current = existing.FirstOrDefault(g => g.GradeLevelId == row.GradeLevelId);
                    if (current?.ShiftId == row.ShiftId) continue;
                    changed.Add(row);
                    if (row.ShiftId != null && !shifts[row.ShiftId.Value].IsActive)
                        return ServiceResult<int>.Fail(ServiceErrorKind.Validation, "An inactive shift cannot become the default shift of a level.");
                    if (current != null) _db.ShiftGradeLevels.Remove(current);
                    if (row.ShiftId != null)
                        _db.ShiftGradeLevels.Add(new ShiftGradeLevel
                        {
                            ShiftId = row.ShiftId.Value, GradeLevelId = row.GradeLevelId, SchoolYearId = year.Id,
                            InstitutionId = InstitutionId, CreatedAt = now, CreatedByUserId = _tenant.UserId
                        });
                }
                // The removed rows go first, so a level can move to another shift in one save.
                await _db.SaveChangesAsync();

                // Classes that follow the default of their level: moved with it on request; when the level loses its
                // default they keep their shift, which becomes their own. Custom shifts are never touched.
                var moved = 0;
                foreach (var row in changed)
                {
                    var inherited = _db.StudentClasses.Where(c => c.SchoolYearId == year.Id && c.GradeLevelId == row.GradeLevelId && c.IsShiftInherited);
                    if (row.ShiftId == null)
                        await inherited.ExecuteUpdateAsync(c => c.SetProperty(x => x.IsShiftInherited, false));
                    else if (input.UpdateInheritedClasses)
                        moved += await inherited.Where(c => c.ShiftId != row.ShiftId).ExecuteUpdateAsync(c => c
                            .SetProperty(x => x.ShiftId, row.ShiftId!.Value).SetProperty(x => x.UpdatedAt, now).SetProperty(x => x.UpdatedByUserId, _tenant.UserId));
                    else
                        await inherited.Where(c => c.ShiftId != row.ShiftId).ExecuteUpdateAsync(c => c.SetProperty(x => x.IsShiftInherited, false));
                }
                return ServiceResult<int>.Ok(moved);
            }, InstitutionTx.Conflict<int>);
        }
    }
}
