using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.Infrastructure;
using DocumentPortal.Services.Institutions;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Infrastructure
{
    public interface IRoomTypeService
    {
        InfrastructurePermissions Permissions { get; }

        /// <summary>System types and the active institution's own types, with the institution's room counts.</summary>
        Task<ServiceResult<IReadOnlyList<RoomTypeListItem>>> ListAsync();
        /// <summary>Active types a room can be given (system + own).</summary>
        Task<IReadOnlyList<RoomType>> ListSelectableAsync();
        Task<ServiceResult<RoomType>> GetAsync(int id);

        // Own types of the active institution (InstitutionAdmin, TimetableManager). System types are read only here.
        Task<ServiceResult<int>> CreateAsync(RoomTypeInput input);
        Task<ServiceResult> UpdateAsync(int id, RoomTypeInput input, byte[]? rowVersion);
        Task<ServiceResult> ActivateAsync(int id);
        /// <summary>Refused while active rooms use the type, unless they are deactivated or moved to another type.</summary>
        Task<ServiceResult> DeactivateAsync(int id, DependentRoomsAction action, int? targetTypeId);
        /// <summary>Only own types never used by a room.</summary>
        Task<ServiceResult> DeleteAsync(int id);

        // System types (platform administrator).
        Task<ServiceResult<IReadOnlyList<RoomTypeListItem>>> ListSystemAsync();
        Task<ServiceResult<int>> CreateSystemAsync(RoomTypeInput input);
        Task<ServiceResult> UpdateSystemAsync(int id, RoomTypeInput input, byte[]? rowVersion);
        /// <summary>A system type used by active rooms of any institution cannot be deactivated.</summary>
        Task<ServiceResult> SetSystemActiveAsync(int id, bool isActive);
    }

    public sealed record RoomTypeListItem(
        int Id, string Code, string Name, string? Description, string Color, bool IsSystem, bool IsActive,
        int ActiveRooms, int AllRooms);

    public class RoomTypeService : IRoomTypeService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public RoomTypeService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        public InfrastructurePermissions Permissions => InfrastructurePermissions.For(_tenant);

        public async Task<ServiceResult<IReadOnlyList<RoomTypeListItem>>> ListAsync()
        {
            if (!Permissions.CanView) return ServiceResult<IReadOnlyList<RoomTypeListItem>>.Forbidden();
            // Filters: system + own types; rooms of the active institution only.
            var items = await _db.RoomTypes.AsNoTracking()
                .OrderByDescending(t => t.IsSystem).ThenBy(t => t.Name)
                .Select(t => new RoomTypeListItem(t.Id, t.Code, t.Name, t.Description, t.Color, t.IsSystem, t.IsActive,
                    _db.Rooms.Count(r => r.RoomTypeId == t.Id && r.IsActive),
                    _db.Rooms.Count(r => r.RoomTypeId == t.Id)))
                .ToListAsync();
            return ServiceResult<IReadOnlyList<RoomTypeListItem>>.Ok(items);
        }

        public async Task<IReadOnlyList<RoomType>> ListSelectableAsync() =>
            await _db.RoomTypes.AsNoTracking().Where(t => t.IsActive)
                .OrderByDescending(t => t.IsSystem).ThenBy(t => t.Name).ToListAsync();

        public async Task<ServiceResult<RoomType>> GetAsync(int id)
        {
            if (!Permissions.CanView && !Permissions.CanManageSystemTypes) return ServiceResult<RoomType>.Forbidden();
            var type = Permissions.CanView
                ? await _db.RoomTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id)
                : await _db.RoomTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id && t.IsSystem);
            return type == null ? ServiceResult<RoomType>.NotFound() : ServiceResult<RoomType>.Ok(type);
        }

        public async Task<ServiceResult<int>> CreateAsync(RoomTypeInput input)
        {
            if (!Permissions.CanManageRoomTypes) return ServiceResult<int>.Forbidden();
            input.Normalize();
            var institutionId = _tenant.InstitutionId!.Value;
            return await InfrastructureTx.RunAsync(_db, institutionId, async () =>
            {
                var conflict = await CheckOwnCodeAsync(null, input.Code);
                if (conflict != null) return ServiceResult<int>.From(conflict);
                var type = new RoomType
                {
                    InstitutionId = institutionId,
                    IsSystem = false,
                    CreatedAt = DateTime.UtcNow,
                    CreatedByUserId = _tenant.UserId
                };
                Apply(input, type);
                _db.RoomTypes.Add(type);
                await _db.SaveChangesAsync();
                return ServiceResult<int>.Ok(type.Id);
            }, InfrastructureTx.Conflict<int>);
        }

        public async Task<ServiceResult> UpdateAsync(int id, RoomTypeInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManageRoomTypes) return ServiceResult.Forbidden();
            input.Normalize();
            return await InfrastructureTx.RunAsync(_db, _tenant.InstitutionId!.Value, async () =>
            {
                var type = await _db.RoomTypes.FirstOrDefaultAsync(t => t.Id == id);
                if (type == null) return ServiceResult.NotFound();
                if (type.IsSystem) return SystemReadOnly();
                if (rowVersion != null && !rowVersion.SequenceEqual(type.RowVersion)) return InfrastructureTx.Conflict();
                var conflict = await CheckOwnCodeAsync(id, input.Code);
                if (conflict != null) return conflict;
                Apply(input, type);
                type.UpdatedAt = DateTime.UtcNow;
                type.UpdatedByUserId = _tenant.UserId;
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InfrastructureTx.Conflict);
        }

        public async Task<ServiceResult> ActivateAsync(int id)
        {
            if (!Permissions.CanManageRoomTypes) return ServiceResult.Forbidden();
            var type = await _db.RoomTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);
            if (type == null) return ServiceResult.NotFound();
            if (type.IsSystem) return SystemReadOnly();
            await _db.RoomTypes.Where(t => t.Id == id && !t.IsSystem)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.IsActive, true)
                    .SetProperty(t => t.UpdatedAt, DateTime.UtcNow).SetProperty(t => t.UpdatedByUserId, _tenant.UserId));
            return ServiceResult.Ok();
        }

        public async Task<ServiceResult> DeactivateAsync(int id, DependentRoomsAction action, int? targetTypeId)
        {
            if (!Permissions.CanManageRoomTypes) return ServiceResult.Forbidden();
            return await InfrastructureTx.RunAsync(_db, _tenant.InstitutionId!.Value, async () =>
            {
                var type = await _db.RoomTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);
                if (type == null) return ServiceResult.NotFound();
                if (type.IsSystem) return SystemReadOnly();

                var now = DateTime.UtcNow;
                var userId = _tenant.UserId;
                var rooms = _db.Rooms.Where(r => r.RoomTypeId == id && r.IsActive);
                if (await rooms.AnyAsync())
                {
                    switch (action)
                    {
                        case DependentRoomsAction.DeactivateRooms:
                            await rooms.ExecuteUpdateAsync(s => s.SetProperty(r => r.IsActive, false)
                                .SetProperty(r => r.UpdatedAt, now).SetProperty(r => r.UpdatedByUserId, userId));
                            break;
                        case DependentRoomsAction.MoveRooms:
                            if (targetTypeId == null || targetTypeId == id
                                || !await _db.RoomTypes.AnyAsync(t => t.Id == targetTypeId && t.IsActive))
                                return ServiceResult.Fail(ServiceErrorKind.Validation, "Choose another active room type.", "TargetId");
                            await rooms.ExecuteUpdateAsync(s => s.SetProperty(r => r.RoomTypeId, targetTypeId.Value)
                                .SetProperty(r => r.UpdatedAt, now).SetProperty(r => r.UpdatedByUserId, userId));
                            break;
                        default:
                            return ServiceResult.Fail(ServiceErrorKind.Conflict,
                                "Active rooms are assigned to it. Choose what happens to them first.");
                    }
                }
                await _db.RoomTypes.Where(t => t.Id == id && !t.IsSystem)
                    .ExecuteUpdateAsync(s => s.SetProperty(t => t.IsActive, false)
                        .SetProperty(t => t.UpdatedAt, now).SetProperty(t => t.UpdatedByUserId, userId));
                return ServiceResult.Ok();
            }, InfrastructureTx.Conflict);
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            if (!Permissions.CanManageRoomTypes) return ServiceResult.Forbidden();
            var type = await _db.RoomTypes.FirstOrDefaultAsync(t => t.Id == id);
            if (type == null) return ServiceResult.NotFound();
            if (type.IsSystem) return SystemReadOnly();
            if (await _db.Rooms.AnyAsync(r => r.RoomTypeId == id))
                return ServiceResult.Fail(ServiceErrorKind.Conflict, "The room type is used by rooms and cannot be deleted. Deactivate it instead.");
            _db.RoomTypes.Remove(type);
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return ServiceResult.Fail(ServiceErrorKind.Conflict, "The room type is used by rooms and cannot be deleted. Deactivate it instead.");
            }
            return ServiceResult.Ok();
        }

        // ---- System types (platform administrator) ----

        public async Task<ServiceResult<IReadOnlyList<RoomTypeListItem>>> ListSystemAsync()
        {
            if (!Permissions.CanManageSystemTypes) return ServiceResult<IReadOnlyList<RoomTypeListItem>>.Forbidden();
            var items = await _db.RoomTypes.IgnoreQueryFilters().AsNoTracking()
                .Where(t => t.IsSystem)
                .OrderBy(t => t.Name)
                .Select(t => new RoomTypeListItem(t.Id, t.Code, t.Name, t.Description, t.Color, true, t.IsActive,
                    _db.Rooms.IgnoreQueryFilters().Count(r => r.RoomTypeId == t.Id && r.IsActive),
                    _db.Rooms.IgnoreQueryFilters().Count(r => r.RoomTypeId == t.Id)))
                .ToListAsync();
            return ServiceResult<IReadOnlyList<RoomTypeListItem>>.Ok(items);
        }

        public async Task<ServiceResult<int>> CreateSystemAsync(RoomTypeInput input)
        {
            if (!Permissions.CanManageSystemTypes) return ServiceResult<int>.Forbidden();
            input.Normalize();
            var conflict = await CheckSystemCodeAsync(null, input.Code);
            if (conflict != null) return ServiceResult<int>.From(conflict);

            var type = new RoomType { IsSystem = true, CreatedAt = DateTime.UtcNow, CreatedByUserId = _tenant.UserId };
            Apply(input, type);
            _db.RoomTypes.Add(type);
            using (_db.BeginPlatformScope())
            {
                try { await _db.SaveChangesAsync(); }
                catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
                {
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, "A room type with this code already exists.", "Code");
                }
            }
            return ServiceResult<int>.Ok(type.Id);
        }

        public async Task<ServiceResult> UpdateSystemAsync(int id, RoomTypeInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManageSystemTypes) return ServiceResult.Forbidden();
            input.Normalize();
            var type = await _db.RoomTypes.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Id == id && t.IsSystem);
            if (type == null) return ServiceResult.NotFound();
            if (rowVersion != null && !rowVersion.SequenceEqual(type.RowVersion)) return InfrastructureTx.Conflict();
            var conflict = await CheckSystemCodeAsync(id, input.Code);
            if (conflict != null) return conflict;

            Apply(input, type);
            type.UpdatedAt = DateTime.UtcNow;
            type.UpdatedByUserId = _tenant.UserId;
            using (_db.BeginPlatformScope())
            {
                try { await _db.SaveChangesAsync(); }
                catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex) || DbErrors.IsConcurrencyConflict(ex))
                {
                    return InfrastructureTx.Conflict();
                }
            }
            return ServiceResult.Ok();
        }

        public async Task<ServiceResult> SetSystemActiveAsync(int id, bool isActive)
        {
            if (!Permissions.CanManageSystemTypes) return ServiceResult.Forbidden();
            var type = await _db.RoomTypes.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(t => t.Id == id && t.IsSystem);
            if (type == null) return ServiceResult.NotFound();
            if (!isActive && await _db.Rooms.IgnoreQueryFilters().AnyAsync(r => r.RoomTypeId == id && r.IsActive))
                return ServiceResult.Fail(ServiceErrorKind.Conflict,
                    "The system room type is used by active rooms of some institutions and cannot be deactivated.");
            await _db.RoomTypes.IgnoreQueryFilters().Where(t => t.Id == id && t.IsSystem)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.IsActive, isActive)
                    .SetProperty(t => t.UpdatedAt, DateTime.UtcNow).SetProperty(t => t.UpdatedByUserId, _tenant.UserId));
            return ServiceResult.Ok();
        }

        private static ServiceResult SystemReadOnly() =>
            ServiceResult.Fail(ServiceErrorKind.Forbidden, "System room types can only be changed by the platform administrator.");

        /// <summary>Own codes are unique in the institution and different from every system code.</summary>
        private async Task<ServiceResult?> CheckOwnCodeAsync(int? id, string code)
        {
            if (await _db.RoomTypes.AnyAsync(t => t.Id != id && t.IsSystem && t.Code == code))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "This code belongs to a system room type. Choose another code.", "Code");
            if (await _db.RoomTypes.AnyAsync(t => t.Id != id && !t.IsSystem && t.Code == code))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "A room type with this code already exists.", "Code");
            return null;
        }

        /// <summary>System codes are unique and must not collide with an own code of any institution.</summary>
        private async Task<ServiceResult?> CheckSystemCodeAsync(int? id, string code)
        {
            if (await _db.RoomTypes.IgnoreQueryFilters().AnyAsync(t => t.Id != id && t.Code == code))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "A room type with this code already exists.", "Code");
            return null;
        }

        private static void Apply(RoomTypeInput input, RoomType type)
        {
            type.Code = input.Code;
            type.Name = input.Name;
            type.Description = input.Description;
            type.Color = input.Color;
        }
    }
}
