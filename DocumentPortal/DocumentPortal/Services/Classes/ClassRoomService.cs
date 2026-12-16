using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Services.Shifts;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Classes;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Classes
{
    /// <summary>Fit of a room as home room of a class (colors of the room assignment tab).</summary>
    public enum RoomFit
    {
        /// <summary>Green: active, large enough, not used by an overlapping shift.</summary>
        Fits,
        /// <summary>Yellow: used by another class whose shift overlaps in time (a possible, not certain, conflict).</summary>
        SharedOverlap,
        /// <summary>Red: fewer seats than students.</summary>
        TooSmall,
        /// <summary>Gray: inactive room (or building).</summary>
        Inactive
    }

    public sealed record RoomUse(int ClassId, string ClassName, int ShiftId, string ShiftName, string ShiftColor);

    public sealed record BoardRoom(LookupRoom Room, IReadOnlyList<RoomUse> Uses);

    /// <summary>Daily window of a shift (first lesson start – last lesson end) on a working day.</summary>
    public sealed record ShiftWindow(int ShiftId, int Day, int Start, int End);

    public sealed record RoomBoard(
        IReadOnlyList<ClassItem> Classes, IReadOnlyList<BoardRoom> Rooms, IReadOnlyList<ShiftCard> Shifts,
        IReadOnlyList<(int A, int B)> OverlappingShifts, IReadOnlyList<int> WorkingDays)
    {
        public bool Overlap(int a, int b) => a == b || OverlappingShifts.Contains((Math.Min(a, b), Math.Max(a, b)));

        public RoomFit Fit(ClassItem cls, BoardRoom room)
        {
            if (!room.Room.IsActive) return RoomFit.Inactive;
            if (room.Room.Capacity < cls.StudentCount) return RoomFit.TooSmall;
            return room.Uses.Any(u => u.ClassId != cls.Id && Overlap(u.ShiftId, cls.ShiftId)) ? RoomFit.SharedOverlap : RoomFit.Fits;
        }

        /// <summary>The classes of the room whose shift overlaps the one of the class (they explain a yellow room).</summary>
        public IEnumerable<RoomUse> OverlapsWith(ClassItem cls, BoardRoom room) =>
            room.Uses.Where(u => u.ClassId != cls.Id && Overlap(u.ShiftId, cls.ShiftId));
    }

    public interface IClassRoomService
    {
        ClassPermissions Permissions { get; }
        Task<ServiceResult<RoomBoard>> GetBoardAsync(int yearId);
        /// <summary>Sets (or clears) the home room; refused for inactive or too small rooms, overlaps are only reported.</summary>
        Task<ServiceResult<IReadOnlyList<string>>> AssignAsync(RoomAssignInput input);
    }

    public class ClassRoomService : IClassRoomService
    {
        public const string Overlaps = "The room is also the home room of {0}, in shifts that overlap in time.";

        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;
        private readonly IShiftService _shifts;
        private readonly IStudentClassService _classes;

        public ClassRoomService(ApplicationDbContext db, ITenantContext tenant, IShiftService shifts, IStudentClassService classes)
        {
            _db = db;
            _tenant = tenant;
            _shifts = shifts;
            _classes = classes;
        }

        public ClassPermissions Permissions => ClassPermissions.For(_tenant);
        private int InstitutionId => _tenant.InstitutionId!.Value;

        /// <summary>Windows of a shift on every working day: the custom program of the day, else the standard one.</summary>
        public static IEnumerable<ShiftWindow> Windows(ShiftCard shift, IEnumerable<int> workingDays)
        {
            foreach (var day in workingDays)
            {
                var totals = shift.CustomDays.FirstOrDefault(d => d.Day == day)?.Totals ?? shift.Totals;
                if (totals.Start != null && totals.End != null) yield return new ShiftWindow(shift.Id, day, totals.Start.Value, totals.End.Value);
            }
        }

        /// <summary>Pairs of shifts (smaller id first) whose windows overlap on at least one working day.</summary>
        public static List<(int A, int B)> OverlappingPairs(IReadOnlyList<ShiftCard> shifts, IReadOnlyList<int> workingDays)
        {
            var windows = shifts.SelectMany(s => Windows(s, workingDays)).ToList();
            var pairs = new List<(int, int)>();
            foreach (var a in shifts)
            foreach (var b in shifts.Where(b => b.Id > a.Id))
                if (windows.Where(w => w.ShiftId == a.Id).Any(wa => windows.Any(wb => wb.ShiftId == b.Id && wb.Day == wa.Day
                        && TimeSlotMath.Overlap(new Interval(wa.Start, wa.End), new Interval(wb.Start, wb.End)) > 0)))
                    pairs.Add((a.Id, b.Id));
            return pairs;
        }

        public async Task<ServiceResult<RoomBoard>> GetBoardAsync(int yearId)
        {
            if (!Permissions.CanView) return ServiceResult<RoomBoard>.Forbidden();
            var year = await _shifts.GetYearAsync(yearId);
            if (year == null) return ServiceResult<RoomBoard>.NotFound();
            var list = await _classes.ListAsync(yearId, new ClassFilter { Status = "active" });
            if (!list.Succeeded) return ServiceResult<RoomBoard>.From(list);
            var lookups = await _classes.GetLookupsAsync(yearId);
            var classes = list.Value!.Items;
            var rooms = lookups.Rooms.Select(r => new BoardRoom(r, classes.Where(c => c.HomeRoomId == r.Id)
                .Select(c => new RoomUse(c.Id, c.DisplayName, c.ShiftId, c.ShiftName, c.ShiftColor)).ToList())).ToList();
            var days = year.WorkingDays;
            return ServiceResult<RoomBoard>.Ok(new RoomBoard(classes, rooms, lookups.Shifts, OverlappingPairs(lookups.Shifts, days), days));
        }

        public async Task<ServiceResult<IReadOnlyList<string>>> AssignAsync(RoomAssignInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<IReadOnlyList<string>>.Forbidden();
            return await InstitutionTx.RunAsync(_db, InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var cls = await _db.StudentClasses.FirstOrDefaultAsync(c => c.Id == input.ClassId);
                if (cls == null) return ServiceResult<IReadOnlyList<string>>.NotFound();
                var (year, closed) = await StudentClassService.OpenYearAsync(_shifts, cls.SchoolYearId);
                if (closed != null) return ServiceResult<IReadOnlyList<string>>.From(closed);
                var warnings = new List<string>();
                if (input.RoomId != null)
                {
                    var room = await _db.Rooms.AsNoTracking().Where(r => r.Id == input.RoomId)
                        .Select(r => new { r.Code, r.Capacity, Active = r.IsActive && (r.Building == null || r.Building.IsActive) }).FirstOrDefaultAsync();
                    if (room == null || !room.Active)
                        return ServiceResult<IReadOnlyList<string>>.Fail(ServiceErrorKind.Validation, "Inactive rooms cannot be assigned.");
                    if (room.Capacity < cls.StudentCount)
                        return ServiceResult<IReadOnlyList<string>>.Fail(ServiceErrorKind.Validation,
                            new ServiceMessage(ClassRules.RoomTooSmall, room.Code, room.Capacity, cls.StudentCount));
                    var others = await _db.StudentClasses.AsNoTracking()
                        .Where(c => c.HomeRoomId == input.RoomId && c.Id != cls.Id && c.SchoolYearId == cls.SchoolYearId && c.IsActive)
                        .Select(c => new { c.DisplayName, c.ShiftId }).ToListAsync();
                    if (others.Count > 0)
                    {
                        var shifts = (await _shifts.ListAsync(cls.SchoolYearId)).Value ?? Array.Empty<ShiftCard>();
                        var pairs = OverlappingPairs(shifts, year!.WorkingDays);
                        warnings.AddRange(others.Where(o => o.ShiftId == cls.ShiftId
                                                            || pairs.Contains((Math.Min(o.ShiftId, cls.ShiftId), Math.Max(o.ShiftId, cls.ShiftId))))
                            .Select(o => o.DisplayName).OrderBy(n => n));
                    }
                }
                cls.HomeRoomId = input.RoomId;
                cls.UpdatedAt = DateTime.UtcNow;
                cls.UpdatedByUserId = _tenant.UserId;
                await _db.SaveChangesAsync();
                return ServiceResult<IReadOnlyList<string>>.Ok(warnings);
            }, InstitutionTx.Conflict<IReadOnlyList<string>>);
        }
    }
}
