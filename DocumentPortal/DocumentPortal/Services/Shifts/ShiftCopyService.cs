using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.Shifts;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Shifts;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Shifts
{
    public enum ShiftCopyState
    {
        /// <summary>No shift of the target year has the code (or the name): it is created.</summary>
        New,
        /// <summary>A shift of the target year has the same code: skipped, or replaced with explicit confirmation.</summary>
        Exists,
        /// <summary>Another shift of the target year has the same name (different code): not copied.</summary>
        NameTaken
    }

    public sealed record ShiftCopyRow(int SourceId, string Code, string Name, string Color, ProgramTotals Totals, int LessonCount,
        IReadOnlyList<int> CustomDays, IReadOnlyList<int> DroppedDays, IReadOnlyList<string> Levels, ShiftCopyState State, int? TargetId);

    public sealed record ShiftCopyPreview(ShiftYear Target, ShiftYear? Source, IReadOnlyList<ShiftYear> Sources, IReadOnlyList<ShiftCopyRow> Rows);

    public sealed record ShiftCopyOutcome(int Created, int Overwritten, int Skipped, int LevelsAssigned);

    /// <summary>"Take over the shifts from the previous year": shifts, parameters, special breaks, slots, custom days, levels.</summary>
    public interface IShiftCopyService
    {
        /// <summary>Preview; without <paramref name="sourceYearId"/> the latest year before the target is proposed.</summary>
        Task<ServiceResult<ShiftCopyPreview>> PreviewAsync(int targetYearId, int? sourceYearId);
        Task<ServiceResult<ShiftCopyOutcome>> ApplyAsync(int targetYearId, ShiftCopyInput input);
    }

    public class ShiftCopyService : IShiftCopyService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;
        private readonly IShiftService _shifts;

        public ShiftCopyService(ApplicationDbContext db, ITenantContext tenant, IShiftService shifts)
        {
            _db = db;
            _tenant = tenant;
            _shifts = shifts;
        }

        private int InstitutionId => _tenant.InstitutionId!.Value;

        public async Task<ServiceResult<ShiftCopyPreview>> PreviewAsync(int targetYearId, int? sourceYearId)
        {
            if (!_shifts.Permissions.CanManage) return ServiceResult<ShiftCopyPreview>.Forbidden();
            var years = await _db.SchoolYears.AsNoTracking().OrderByDescending(y => y.StartDate)
                .Select(y => new { Year = new ShiftYear(y.Id, y.Name, y.Status, y.WorkingDaysMask), y.StartDate }).ToListAsync();
            var target = years.FirstOrDefault(y => y.Year.Id == targetYearId);
            if (target == null) return ServiceResult<ShiftCopyPreview>.NotFound();
            var sources = years.Where(y => y.Year.Id != targetYearId).ToList();
            var source = sourceYearId != null ? sources.FirstOrDefault(y => y.Year.Id == sourceYearId)
                : sources.FirstOrDefault(y => y.StartDate < target.StartDate) ?? sources.FirstOrDefault();
            if (source == null)
                return ServiceResult<ShiftCopyPreview>.Ok(new ShiftCopyPreview(target.Year, null, Array.Empty<ShiftYear>(), Array.Empty<ShiftCopyRow>()));

            var sourceShifts = await LoadAsync(source.Year.Id);
            var targetShifts = await _db.Shifts.AsNoTracking().Where(s => s.SchoolYearId == targetYearId).Select(s => new { s.Id, s.Code, s.Name }).ToListAsync();
            var rows = sourceShifts.Select(s =>
            {
                var byCode = targetShifts.FirstOrDefault(t => string.Equals(t.Code, s.Code, StringComparison.OrdinalIgnoreCase));
                var byName = targetShifts.FirstOrDefault(t => string.Equals(t.Name, s.Name, StringComparison.OrdinalIgnoreCase));
                var state = byCode != null ? ShiftCopyState.Exists
                    : byName != null ? ShiftCopyState.NameTaken : ShiftCopyState.New;
                var days = s.TimeSlots.Where(t => t.DayOfWeek != null).Select(t => (int)t.DayOfWeek!.Value).Distinct().OrderBy(d => d).ToList();
                var standard = TimeSlotGenerationService.Standard(s);
                return new ShiftCopyRow(s.Id, s.Code, s.Name, s.Color, TimeSlotMath.Totals(standard), standard.Count,
                    days, days.Where(d => !target.Year.IsWorkingDay(d)).ToList(),
                    s.GradeLevels.Where(g => g.GradeLevel != null).OrderBy(g => g.GradeLevel!.GradeNumber).Select(g => g.GradeLevel!.ShortName).ToList(),
                    state, byCode?.Id);
            }).OrderBy(r => r.Totals.Start).ThenBy(r => r.Name).ToList();
            return ServiceResult<ShiftCopyPreview>.Ok(new ShiftCopyPreview(target.Year, source.Year, sources.Select(y => y.Year).ToList(), rows));
        }

        private Task<List<Shift>> LoadAsync(int yearId) => _db.Shifts.AsNoTracking().Where(s => s.SchoolYearId == yearId)
            .Include(s => s.Breaks).Include(s => s.TimeSlots).Include(s => s.GradeLevels).ThenInclude(g => g.GradeLevel)
            .AsSplitQuery().ToListAsync();

        public async Task<ServiceResult<ShiftCopyOutcome>> ApplyAsync(int targetYearId, ShiftCopyInput input)
        {
            if (!_shifts.Permissions.CanManage) return ServiceResult<ShiftCopyOutcome>.Forbidden();
            if (input.Overwrite && !input.ConfirmOverwrite)
                return ServiceResult<ShiftCopyOutcome>.Fail(ServiceErrorKind.Validation,
                    "Confirm that the existing shifts with the same code are replaced.", nameof(ShiftCopyInput.ConfirmOverwrite));
            if (input.Selected.Count == 0)
                return ServiceResult<ShiftCopyOutcome>.Fail(ServiceErrorKind.Validation, "Select at least one shift.", nameof(ShiftCopyInput.Selected));
            var target = await _shifts.GetYearAsync(targetYearId);
            var source = await _shifts.GetYearAsync(input.SourceYearId);
            if (target == null || source == null || source.Id == target.Id) return ServiceResult<ShiftCopyOutcome>.NotFound();
            if (target.IsClosed)
                return ServiceResult<ShiftCopyOutcome>.Fail(ServiceErrorKind.Conflict, new ServiceMessage(ShiftService.ClosedYear, target.Name));

            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var sourceShifts = (await LoadAsync(source.Id)).Where(s => input.Selected.Contains(s.Id)).ToList();
                var targetShifts = await _db.Shifts.Where(s => s.SchoolYearId == target.Id)
                    .Include(s => s.Breaks).Include(s => s.TimeSlots).AsSplitQuery().ToListAsync();
                var now = DateTime.UtcNow;
                int created = 0, overwritten = 0, skipped = 0, levels = 0;
                var copied = new List<(Shift Source, Shift Target)>();
                foreach (var s in sourceShifts)
                {
                    var existing = targetShifts.FirstOrDefault(t => string.Equals(t.Code, s.Code, StringComparison.OrdinalIgnoreCase));
                    if (existing == null && targetShifts.Any(t => string.Equals(t.Name, s.Name, StringComparison.OrdinalIgnoreCase)))
                    {
                        skipped++;
                        continue;
                    }
                    if (existing != null && !input.Overwrite)
                    {
                        skipped++;
                        continue;
                    }
                    var shift = existing;
                    if (shift == null)
                    {
                        shift = new Shift
                        {
                            InstitutionId = InstitutionId, SchoolYearId = target.Id, Code = s.Code, Name = s.Name,
                            CreatedAt = now, CreatedByUserId = _tenant.UserId
                        };
                        _db.Shifts.Add(shift);
                        targetShifts.Add(shift);
                        created++;
                    }
                    else
                    {
                        _db.ShiftBreaks.RemoveRange(shift.Breaks);
                        _db.TimeSlots.RemoveRange(shift.TimeSlots);
                        shift.Breaks.Clear();
                        shift.TimeSlots.Clear();
                        shift.Name = s.Name;
                        shift.UpdatedAt = now;
                        shift.UpdatedByUserId = _tenant.UserId;
                        overwritten++;
                    }
                    shift.StartTime = s.StartTime;
                    shift.LessonDurationMinutes = s.LessonDurationMinutes;
                    shift.BreakDurationMinutes = s.BreakDurationMinutes;
                    shift.MaxLessonsPerDay = s.MaxLessonsPerDay;
                    shift.Color = s.Color;
                    shift.DisplayOrder = s.DisplayOrder;
                    shift.IsActive = s.IsActive;
                    shift.Notes = s.Notes;
                    foreach (var b in s.Breaks)
                        shift.Breaks.Add(new ShiftBreak { InstitutionId = InstitutionId, AfterLessonNo = b.AfterLessonNo, DurationMinutes = b.DurationMinutes, Name = b.Name });
                    foreach (var t in s.TimeSlots)
                    {
                        if (t.DayOfWeek != null && (!input.CopyCustomDays || !target.IsWorkingDay(t.DayOfWeek.Value))) continue;
                        shift.TimeSlots.Add(new TimeSlot
                        {
                            InstitutionId = InstitutionId, DayOfWeek = t.DayOfWeek, LessonNo = t.LessonNo, StartTime = t.StartTime,
                            EndTime = t.EndTime, IsManuallyEdited = t.IsManuallyEdited, IsActive = t.IsActive,
                            CreatedAt = now, CreatedByUserId = _tenant.UserId
                        });
                    }
                    copied.Add((s, shift));
                }
                // Removed slots go before the new ones (same lesson numbers of a replaced shift).
                await _db.SaveChangesAsync();

                if (input.CopyLevels)
                {
                    var assigned = await _db.ShiftGradeLevels.Where(g => g.SchoolYearId == target.Id).ToListAsync();
                    var activeLevels = await _db.GradeLevels.Where(l => l.IsActive).Select(l => l.Id).ToListAsync();
                    foreach (var (s, shift) in copied)
                    {
                        if (!shift.IsActive) continue;
                        foreach (var g in s.GradeLevels.Where(g => activeLevels.Contains(g.GradeLevelId)))
                        {
                            var current = assigned.FirstOrDefault(a => a.GradeLevelId == g.GradeLevelId);
                            // Levels that already have a default shift keep it, unless replacing was confirmed.
                            if (current != null && (!input.Overwrite || current.ShiftId == shift.Id)) continue;
                            if (current != null)
                            {
                                _db.ShiftGradeLevels.Remove(current);
                                assigned.Remove(current);
                            }
                            var row = new ShiftGradeLevel
                            {
                                ShiftId = shift.Id, GradeLevelId = g.GradeLevelId, SchoolYearId = target.Id, InstitutionId = InstitutionId,
                                CreatedAt = now, CreatedByUserId = _tenant.UserId
                            };
                            _db.ShiftGradeLevels.Add(row);
                            assigned.Add(row);
                            levels++;
                        }
                    }
                    await _db.SaveChangesAsync();
                }
                return ServiceResult<ShiftCopyOutcome>.Ok(new ShiftCopyOutcome(created, overwritten, skipped, levels));
            }, InstitutionTx.Conflict<ShiftCopyOutcome>);
        }
    }
}
