using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Data.Configurations.Infrastructure;
using DocumentPortal.Models.Infrastructure;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Infrastructure
{
    public interface IRoomService
    {
        InfrastructurePermissions Permissions { get; }
        Task<ServiceResult<RoomListResult>> ListAsync(RoomFilter filter);
        Task<ServiceResult<Room>> GetAsync(int id);
        Task<ServiceResult<int>> CreateAsync(RoomInput input);
        Task<ServiceResult> UpdateAsync(int id, RoomInput input, byte[]? rowVersion);
        Task<ServiceResult> SetActiveAsync(int id, bool isActive);
        /// <summary>Only rooms without dependent data (none exists yet; timetable entries will be checked later).</summary>
        Task<ServiceResult> DeleteAsync(int id);

        /// <summary>Rooms that would be generated, with the codes that already exist marked.</summary>
        Task<ServiceResult<IReadOnlyList<GeneratedRoom>>> PreviewAsync(RoomGenerationInput input);
        /// <summary>Creates the selected rooms in one transaction; existing codes are never overwritten (skipped).</summary>
        Task<ServiceResult<RoomGenerationResult>> GenerateAsync(RoomGenerationInput input);
    }

    public sealed record RoomListItem(
        int Id, string Code, string Name, int RoomTypeId, string RoomTypeName, string RoomTypeColor,
        int? BuildingId, string? BuildingName, short? Floor, short Capacity, short? EquippedSeats,
        byte MaxConcurrentActivities, bool IsActive, string? Notes);

    public sealed record RoomTypeCount(string Name, string Color, int Count);

    /// <summary>Summary of the active rooms of the institution (independent of the filters).</summary>
    public sealed record RoomSummary(int ActiveRooms, int TotalSeats, int EquippedSeats, IReadOnlyList<RoomTypeCount> ByType);

    public sealed record RoomListResult(IReadOnlyList<RoomListItem> Items, RoomSummary Summary, IReadOnlyList<short> Floors);

    public sealed record GeneratedRoom(string Code, string Name, bool Exists);

    public sealed record RoomGenerationResult(int Created, int Skipped);

    public class RoomService : IRoomService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public RoomService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        public InfrastructurePermissions Permissions => InfrastructurePermissions.For(_tenant);

        public async Task<ServiceResult<RoomListResult>> ListAsync(RoomFilter filter)
        {
            if (!Permissions.CanView) return ServiceResult<RoomListResult>.Forbidden();

            var query = _db.Rooms.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var term = filter.Search.Trim();
                query = query.Where(r => r.Code.Contains(term) || r.Name.Contains(term));
            }
            if (filter.BuildingId == 0) query = query.Where(r => r.BuildingId == null);
            else if (filter.BuildingId != null) query = query.Where(r => r.BuildingId == filter.BuildingId);
            if (filter.Floor != null) query = query.Where(r => r.Floor == filter.Floor);
            if (filter.RoomTypeId != null) query = query.Where(r => r.RoomTypeId == filter.RoomTypeId);
            if (filter.MinCapacity != null) query = query.Where(r => r.Capacity >= filter.MinCapacity);
            if (filter.Status == "active") query = query.Where(r => r.IsActive);
            else if (filter.Status == "inactive") query = query.Where(r => !r.IsActive);

            var items = await query
                .OrderBy(r => r.Building == null).ThenBy(r => r.Building!.Code).ThenBy(r => r.Code)
                .Select(r => new RoomListItem(r.Id, r.Code, r.Name, r.RoomTypeId, r.RoomType!.Name, r.RoomType.Color,
                    r.BuildingId, r.Building == null ? null : r.Building.Name, r.Floor, r.Capacity, r.EquippedSeats,
                    r.MaxConcurrentActivities, r.IsActive, r.Notes))
                .ToListAsync();

            var active = _db.Rooms.AsNoTracking().Where(r => r.IsActive);
            var byType = await active
                .GroupBy(r => new { r.RoomType!.Name, r.RoomType.Color })
                .Select(g => new RoomTypeCount(g.Key.Name, g.Key.Color, g.Count()))
                .ToListAsync();
            var summary = new RoomSummary(
                await active.CountAsync(),
                await active.SumAsync(r => (int?)r.Capacity) ?? 0,
                await active.SumAsync(r => (int?)r.EquippedSeats) ?? 0,
                byType.OrderByDescending(t => t.Count).ThenBy(t => t.Name).ToList());
            var floors = await _db.Rooms.AsNoTracking().Where(r => r.Floor != null)
                .Select(r => r.Floor!.Value).Distinct().OrderBy(f => f).ToListAsync();

            return ServiceResult<RoomListResult>.Ok(new RoomListResult(items, summary, floors));
        }

        public async Task<ServiceResult<Room>> GetAsync(int id)
        {
            if (!Permissions.CanView) return ServiceResult<Room>.Forbidden();
            var room = await _db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id);
            return room == null ? ServiceResult<Room>.NotFound() : ServiceResult<Room>.Ok(room);
        }

        public async Task<ServiceResult<int>> CreateAsync(RoomInput input)
        {
            if (!Permissions.CanManageRooms) return ServiceResult<int>.Forbidden();
            input.Normalize();
            var invalid = await ValidateAsync(input, null);
            if (invalid != null) return ServiceResult<int>.From(invalid);

            return await InfrastructureTx.RunAsync(_db, _tenant.InstitutionId!.Value, async () =>
            {
                if (await _db.Rooms.AnyAsync(r => r.Code == input.Code))
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, "A room with this code already exists.", "Code");
                var room = new Room
                {
                    InstitutionId = _tenant.InstitutionId!.Value,
                    CreatedAt = DateTime.UtcNow,
                    CreatedByUserId = _tenant.UserId
                };
                Apply(input, room);
                _db.Rooms.Add(room);
                await _db.SaveChangesAsync();
                return ServiceResult<int>.Ok(room.Id);
            }, InfrastructureTx.Conflict<int>);
        }

        public async Task<ServiceResult> UpdateAsync(int id, RoomInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManageRooms) return ServiceResult.Forbidden();
            input.Normalize();

            return await InfrastructureTx.RunAsync(_db, _tenant.InstitutionId!.Value, async () =>
            {
                var room = await _db.Rooms.FirstOrDefaultAsync(r => r.Id == id);
                if (room == null) return ServiceResult.NotFound();
                if (rowVersion != null && !rowVersion.SequenceEqual(room.RowVersion)) return InfrastructureTx.Conflict();
                var invalid = await ValidateAsync(input, room);
                if (invalid != null) return invalid;
                if (await _db.Rooms.AnyAsync(r => r.Id != id && r.Code == input.Code))
                    return ServiceResult.Fail(ServiceErrorKind.Validation, "A room with this code already exists.", "Code");

                Apply(input, room);
                room.UpdatedAt = DateTime.UtcNow;
                room.UpdatedByUserId = _tenant.UserId;
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InfrastructureTx.Conflict);
        }

        public async Task<ServiceResult> SetActiveAsync(int id, bool isActive)
        {
            if (!Permissions.CanManageRooms) return ServiceResult.Forbidden();
            // Same lock as the deactivation of a building or type, so a room is never activated
            // while its building or type is being deactivated.
            return await InfrastructureTx.RunAsync(_db, _tenant.InstitutionId!.Value, async () =>
            {
                var room = await _db.Rooms.AsNoTracking()
                    .Select(r => new { r.Id, TypeActive = r.RoomType!.IsActive, BuildingActive = r.Building == null || r.Building.IsActive })
                    .FirstOrDefaultAsync(r => r.Id == id);
                if (room == null) return ServiceResult.NotFound();
                // An active room needs an active type and building (the rules of deactivation, seen from the room).
                if (isActive && (!room.TypeActive || !room.BuildingActive))
                    return ServiceResult.Fail(ServiceErrorKind.Conflict,
                        "The room's type or building is inactive. Change the room or activate them first.");

                await _db.Rooms.Where(r => r.Id == id)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsActive, isActive)
                        .SetProperty(r => r.UpdatedAt, DateTime.UtcNow).SetProperty(r => r.UpdatedByUserId, _tenant.UserId));
                return ServiceResult.Ok();
            }, InfrastructureTx.Conflict);
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            if (!Permissions.CanManageRooms) return ServiceResult.Forbidden();
            var room = await _db.Rooms.FirstOrDefaultAsync(r => r.Id == id);
            if (room == null) return ServiceResult.NotFound();
            // No entity references rooms yet (timetables, availability rules come later); the foreign keys
            // added then are Restrict, so the database refuses the delete as soon as dependencies exist.
            _db.Rooms.Remove(room);
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return ServiceResult.Fail(ServiceErrorKind.Conflict, "The room is used and cannot be deleted. Deactivate it instead.");
            }
            return ServiceResult.Ok();
        }

        public async Task<ServiceResult<IReadOnlyList<GeneratedRoom>>> PreviewAsync(RoomGenerationInput input)
        {
            if (!Permissions.CanManageRooms) return ServiceResult<IReadOnlyList<GeneratedRoom>>.Forbidden();
            input.Normalize();
            var invalid = await ValidateGenerationAsync(input);
            if (invalid != null) return ServiceResult<IReadOnlyList<GeneratedRoom>>.From(invalid);

            var candidates = Candidates(input);
            var codes = candidates.Select(c => c.Code).ToList();
            var existing = (await _db.Rooms.Where(r => codes.Contains(r.Code)).Select(r => r.Code).ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            return ServiceResult<IReadOnlyList<GeneratedRoom>>.Ok(
                candidates.Select(c => c with { Exists = existing.Contains(c.Code) }).ToList());
        }

        public async Task<ServiceResult<RoomGenerationResult>> GenerateAsync(RoomGenerationInput input)
        {
            if (!Permissions.CanManageRooms) return ServiceResult<RoomGenerationResult>.Forbidden();
            input.Normalize();
            var invalid = await ValidateGenerationAsync(input);
            if (invalid != null) return ServiceResult<RoomGenerationResult>.From(invalid);

            var selected = input.Selected.Select(s => s.Trim().ToUpperInvariant()).ToHashSet();
            // Only codes of the requested range can be created, whatever the browser posts.
            var candidates = Candidates(input).Where(c => selected.Contains(c.Code)).ToList();
            if (candidates.Count == 0)
                return ServiceResult<RoomGenerationResult>.Fail(ServiceErrorKind.Validation, "Select at least one room to create.");

            var range = Candidates(input).Select(c => c.Code).ToList();
            return await InfrastructureTx.RunAsync(_db, _tenant.InstitutionId!.Value, async () =>
            {
                // Existing codes of the whole range are reported as skipped (selected or not).
                var codes = range;
                var existing = (await _db.Rooms.Where(r => codes.Contains(r.Code)).Select(r => r.Code).ToListAsync())
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                var now = DateTime.UtcNow;
                var created = 0;
                foreach (var candidate in candidates.Where(c => !existing.Contains(c.Code)))
                {
                    _db.Rooms.Add(new Room
                    {
                        InstitutionId = _tenant.InstitutionId!.Value,
                        Code = candidate.Code,
                        Name = candidate.Name,
                        RoomTypeId = input.RoomTypeId!.Value,
                        BuildingId = input.BuildingId,
                        Floor = (short?)input.Floor,
                        Capacity = (short)input.Capacity!.Value,
                        EquippedSeats = (short?)input.EquippedSeats,
                        MaxConcurrentActivities = (byte)input.MaxConcurrentActivities!.Value,
                        IsActive = true,
                        CreatedAt = now,
                        CreatedByUserId = _tenant.UserId
                    });
                    created++;
                }
                await _db.SaveChangesAsync();
                return ServiceResult<RoomGenerationResult>.Ok(new RoomGenerationResult(created, existing.Count));
            }, InfrastructureTx.Conflict<RoomGenerationResult>);
        }

        private static List<GeneratedRoom> Candidates(RoomGenerationInput input)
        {
            var list = new List<GeneratedRoom>();
            for (var n = input.From!.Value; n <= input.To!.Value; n++)
            {
                var number = n.ToString(CultureInfo.InvariantCulture);
                list.Add(new GeneratedRoom(input.CodePrefix + number.PadLeft(input.Digits, '0'), $"{input.NamePrefix} {number}", false));
            }
            return list;
        }

        private async Task<ServiceResult?> ValidateGenerationAsync(RoomGenerationInput input)
        {
            if (input.From == null || input.To == null || input.To < input.From)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The end number must not be smaller than the start number.", "To");
            if (input.To - input.From + 1 > RoomGenerationInput.MaxRooms)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "At most 200 rooms can be generated at once.", "To");
            var longestCode = (input.CodePrefix ?? "").Length + Math.Max(input.Digits, input.To.Value.ToString(CultureInfo.InvariantCulture).Length);
            if (longestCode > InfrastructureLimits.RoomCode)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The generated codes would be longer than 20 characters.", "CodePrefix");
            if (string.IsNullOrEmpty(input.NamePrefix))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "Enter the name prefix.", "NamePrefix");

            return await ValidateAsync(new RoomInput
            {
                Code = "X", Name = "X", RoomTypeId = input.RoomTypeId, Capacity = input.Capacity,
                EquippedSeats = input.EquippedSeats, BuildingId = input.BuildingId, Floor = input.Floor,
                MaxConcurrentActivities = input.MaxConcurrentActivities
            }, null);
        }

        /// <summary>Capacities and references: the type and building must be visible (system or own / own) and active.</summary>
        private async Task<ServiceResult?> ValidateAsync(RoomInput input, Room? current)
        {
            if (string.IsNullOrEmpty(input.Code))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "Enter the room code.", "Code");
            if (string.IsNullOrEmpty(input.Name))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "Enter the room name.", "Name");
            if (input.Capacity is not (>= 1 and <= InfrastructureLimits.MaxCapacity))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The capacity must be greater than zero.", "Capacity");
            if (input.EquippedSeats != null && (input.EquippedSeats < 0 || input.EquippedSeats > input.Capacity))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "Equipped seats must be between 0 and the capacity.", "EquippedSeats");
            if (input.MaxConcurrentActivities is not (>= 1 and <= InfrastructureLimits.MaxConcurrent))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "At least one activity must be possible at a time.", "MaxConcurrentActivities");
            if (input.Floor is < InfrastructureLimits.MinFloor or > InfrastructureLimits.MaxFloor)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The floor is out of range.", "Floor");

            // Filters: system types + own types; own buildings. An id of another institution is simply not found.
            var type = await _db.RoomTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == input.RoomTypeId);
            if (type == null || (!type.IsActive && current?.RoomTypeId != type.Id))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "Choose an active room type.", "RoomTypeId");
            if (input.BuildingId != null)
            {
                var building = await _db.Buildings.AsNoTracking().FirstOrDefaultAsync(b => b.Id == input.BuildingId);
                if (building == null || (!building.IsActive && current?.BuildingId != building.Id))
                    return ServiceResult.Fail(ServiceErrorKind.Validation, "Choose an active building of the institution.", "BuildingId");
            }
            return null;
        }

        private static void Apply(RoomInput input, Room room)
        {
            room.Code = input.Code;
            room.Name = input.Name;
            room.RoomTypeId = input.RoomTypeId!.Value;
            room.Capacity = (short)input.Capacity!.Value;
            room.EquippedSeats = (short?)input.EquippedSeats;
            room.BuildingId = input.BuildingId;
            room.Floor = (short?)input.Floor;
            room.MaxConcurrentActivities = (byte)input.MaxConcurrentActivities!.Value;
            room.Notes = input.Notes;
        }
    }
}
