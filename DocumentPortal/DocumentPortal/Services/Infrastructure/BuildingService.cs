using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Data.Configurations.Infrastructure;
using DocumentPortal.Models.Infrastructure;
using DocumentPortal.Services.Institutions;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Infrastructure
{
    public interface IBuildingService
    {
        InfrastructurePermissions Permissions { get; }
        /// <summary>Buildings of the active institution with their active rooms and total capacity.</summary>
        Task<ServiceResult<IReadOnlyList<BuildingListItem>>> ListAsync();
        Task<ServiceResult<Building>> GetAsync(int id);
        Task<ServiceResult<int>> CreateAsync(BuildingInput input);
        Task<ServiceResult> UpdateAsync(int id, BuildingInput input, byte[]? rowVersion);
        Task<ServiceResult> ActivateAsync(int id);
        /// <summary>
        /// Refused while active rooms are in the building, unless the action says what to do with them:
        /// deactivate them, or move them to another active building (null = no building).
        /// </summary>
        Task<ServiceResult> DeactivateAsync(int id, DependentRoomsAction action, int? targetBuildingId);
        /// <summary>Only buildings without rooms (active or not); their travel times are removed too.</summary>
        Task<ServiceResult> DeleteAsync(int id);

        Task<ServiceResult<TravelTimeMatrix>> GetTravelTimesAsync();
        /// <summary>
        /// Saves the travel times of the active buildings: one value per pair (symmetric), null = unknown
        /// (the row is removed), 0..240 minutes. Keys are (lower id, higher id).
        /// </summary>
        Task<ServiceResult> SaveTravelTimesAsync(IReadOnlyDictionary<(int A, int B), short?> minutes);
    }

    public sealed record BuildingListItem(
        int Id, string Code, string Name, string? Address, bool IsActive, string? Notes,
        int ActiveRooms, int ActiveCapacity, int AllRooms);

    public sealed record TravelTimeMatrix(IReadOnlyList<Building> Buildings, IReadOnlyDictionary<(int A, int B), short> Minutes)
    {
        public short? Get(int x, int y) =>
            x == y ? null : Minutes.TryGetValue(InfrastructureKeys.Pair(x, y), out var m) ? m : null;
    }

    public static class InfrastructureKeys
    {
        /// <summary>Canonical key of an unordered pair of buildings.</summary>
        public static (int A, int B) Pair(int x, int y) => x < y ? (x, y) : (y, x);
    }

    public class BuildingService : IBuildingService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public BuildingService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        public InfrastructurePermissions Permissions => InfrastructurePermissions.For(_tenant);

        public async Task<ServiceResult<IReadOnlyList<BuildingListItem>>> ListAsync()
        {
            if (!Permissions.CanView) return ServiceResult<IReadOnlyList<BuildingListItem>>.Forbidden();
            var items = await _db.Buildings.AsNoTracking()
                .OrderBy(b => b.Code)
                .Select(b => new BuildingListItem(
                    b.Id, b.Code, b.Name, b.Address, b.IsActive, b.Notes,
                    _db.Rooms.Count(r => r.BuildingId == b.Id && r.IsActive),
                    _db.Rooms.Where(r => r.BuildingId == b.Id && r.IsActive).Sum(r => (int?)r.Capacity) ?? 0,
                    _db.Rooms.Count(r => r.BuildingId == b.Id)))
                .ToListAsync();
            return ServiceResult<IReadOnlyList<BuildingListItem>>.Ok(items);
        }

        public async Task<ServiceResult<Building>> GetAsync(int id)
        {
            if (!Permissions.CanView) return ServiceResult<Building>.Forbidden();
            var building = await _db.Buildings.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id);
            return building == null ? ServiceResult<Building>.NotFound() : ServiceResult<Building>.Ok(building);
        }

        public async Task<ServiceResult<int>> CreateAsync(BuildingInput input)
        {
            if (!Permissions.CanManageRooms) return ServiceResult<int>.Forbidden();
            input.Normalize();
            return await InfrastructureTx.RunAsync(_db, _tenant.InstitutionId!.Value, async () =>
            {
                var conflict = await CheckUniqueAsync(null, input);
                if (conflict != null) return ServiceResult<int>.From(conflict);
                var building = new Building
                {
                    InstitutionId = _tenant.InstitutionId!.Value,
                    CreatedAt = DateTime.UtcNow,
                    CreatedByUserId = _tenant.UserId
                };
                Apply(input, building);
                _db.Buildings.Add(building);
                await _db.SaveChangesAsync();
                return ServiceResult<int>.Ok(building.Id);
            }, InfrastructureTx.Conflict<int>);
        }

        public async Task<ServiceResult> UpdateAsync(int id, BuildingInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManageRooms) return ServiceResult.Forbidden();
            input.Normalize();
            return await InfrastructureTx.RunAsync(_db, _tenant.InstitutionId!.Value, async () =>
            {
                var building = await _db.Buildings.FirstOrDefaultAsync(b => b.Id == id);
                if (building == null) return ServiceResult.NotFound();
                if (rowVersion != null && !rowVersion.SequenceEqual(building.RowVersion)) return InfrastructureTx.Conflict();
                var conflict = await CheckUniqueAsync(id, input);
                if (conflict != null) return conflict;
                Apply(input, building);
                building.UpdatedAt = DateTime.UtcNow;
                building.UpdatedByUserId = _tenant.UserId;
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InfrastructureTx.Conflict);
        }

        public async Task<ServiceResult> ActivateAsync(int id)
        {
            if (!Permissions.CanManageRooms) return ServiceResult.Forbidden();
            var changed = await _db.Buildings.Where(b => b.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.IsActive, true)
                    .SetProperty(b => b.UpdatedAt, DateTime.UtcNow)
                    .SetProperty(b => b.UpdatedByUserId, _tenant.UserId));
            return changed == 1 ? ServiceResult.Ok() : ServiceResult.NotFound();
        }

        public async Task<ServiceResult> DeactivateAsync(int id, DependentRoomsAction action, int? targetBuildingId)
        {
            if (!Permissions.CanManageRooms) return ServiceResult.Forbidden();
            return await InfrastructureTx.RunAsync(_db, _tenant.InstitutionId!.Value, async () =>
            {
                var building = await _db.Buildings.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id);
                if (building == null) return ServiceResult.NotFound();

                var now = DateTime.UtcNow;
                var userId = _tenant.UserId;
                var rooms = _db.Rooms.Where(r => r.BuildingId == id && r.IsActive);
                if (await rooms.AnyAsync())
                {
                    switch (action)
                    {
                        case DependentRoomsAction.DeactivateRooms:
                            await rooms.ExecuteUpdateAsync(s => s.SetProperty(r => r.IsActive, false)
                                .SetProperty(r => r.UpdatedAt, now).SetProperty(r => r.UpdatedByUserId, userId));
                            break;
                        case DependentRoomsAction.MoveRooms:
                            if (targetBuildingId == id)
                                return ServiceResult.Fail(ServiceErrorKind.Validation, "Choose another building.", "TargetId");
                            if (targetBuildingId != null && !await _db.Buildings.AnyAsync(b => b.Id == targetBuildingId && b.IsActive))
                                return ServiceResult.Fail(ServiceErrorKind.Validation, "Choose an active building of the institution.", "TargetId");
                            await rooms.ExecuteUpdateAsync(s => s.SetProperty(r => r.BuildingId, targetBuildingId)
                                .SetProperty(r => r.UpdatedAt, now).SetProperty(r => r.UpdatedByUserId, userId));
                            break;
                        default:
                            return ServiceResult.Fail(ServiceErrorKind.Conflict,
                                "Active rooms are assigned to it. Choose what happens to them first.");
                    }
                }

                await _db.Buildings.Where(b => b.Id == id).ExecuteUpdateAsync(s => s.SetProperty(b => b.IsActive, false)
                    .SetProperty(b => b.UpdatedAt, now).SetProperty(b => b.UpdatedByUserId, userId));
                return ServiceResult.Ok();
            }, InfrastructureTx.Conflict);
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            if (!Permissions.CanManageRooms) return ServiceResult.Forbidden();
            return await InfrastructureTx.RunAsync(_db, _tenant.InstitutionId!.Value, async () =>
            {
                if (!await _db.Buildings.AnyAsync(b => b.Id == id)) return ServiceResult.NotFound();
                if (await _db.Rooms.AnyAsync(r => r.BuildingId == id))
                    return ServiceResult.Fail(ServiceErrorKind.Conflict, "The building has rooms and cannot be deleted. Deactivate it instead.");
                // Set-based deletes (the query filter keeps them inside the active institution).
                await _db.BuildingDistances.Where(d => d.BuildingAId == id || d.BuildingBId == id).ExecuteDeleteAsync();
                await _db.Buildings.Where(b => b.Id == id).ExecuteDeleteAsync();
                return ServiceResult.Ok();
            }, InfrastructureTx.Conflict);
        }

        public async Task<ServiceResult<TravelTimeMatrix>> GetTravelTimesAsync()
        {
            if (!Permissions.CanView) return ServiceResult<TravelTimeMatrix>.Forbidden();
            var buildings = await _db.Buildings.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.Code).ToListAsync();
            var minutes = await _db.BuildingDistances.AsNoTracking()
                .ToDictionaryAsync(d => (d.BuildingAId, d.BuildingBId), d => d.TravelMinutes);
            return ServiceResult<TravelTimeMatrix>.Ok(new TravelTimeMatrix(buildings,
                minutes.ToDictionary(kv => (kv.Key.BuildingAId, kv.Key.BuildingBId), kv => kv.Value)));
        }

        public async Task<ServiceResult> SaveTravelTimesAsync(IReadOnlyDictionary<(int A, int B), short?> minutes)
        {
            if (!Permissions.CanManageRooms) return ServiceResult.Forbidden();
            foreach (var ((a, b), value) in minutes)
            {
                if (a == b) return ServiceResult.Fail(ServiceErrorKind.Validation, "A building has no travel time to itself.");
                if (value is < 0 or > InfrastructureLimits.MaxTravelMinutes)
                    return ServiceResult.Fail(ServiceErrorKind.Validation, "Travel times must be between 0 and 240 minutes.");
            }

            var institutionId = _tenant.InstitutionId!.Value;
            return await InfrastructureTx.RunAsync(_db, institutionId, async () =>
            {
                // Only buildings of the active institution (filter); a posted id of another institution is refused.
                var known = (await _db.Buildings.Select(b => b.Id).ToListAsync()).ToHashSet();
                if (minutes.Keys.Any(k => !known.Contains(k.A) || !known.Contains(k.B))) return ServiceResult.NotFound();

                var existing = await _db.BuildingDistances.ToListAsync();
                var now = DateTime.UtcNow;
                foreach (var (key, value) in minutes.Select(kv => (InfrastructureKeys.Pair(kv.Key.A, kv.Key.B), kv.Value)))
                {
                    var row = existing.FirstOrDefault(d => d.BuildingAId == key.Item1 && d.BuildingBId == key.Item2);
                    if (value == null)
                    {
                        if (row != null) _db.BuildingDistances.Remove(row);
                    }
                    else if (row == null)
                    {
                        var added = new BuildingDistance
                        {
                            InstitutionId = institutionId, BuildingAId = key.Item1, BuildingBId = key.Item2,
                            TravelMinutes = value.Value, UpdatedAt = now, UpdatedByUserId = _tenant.UserId
                        };
                        _db.BuildingDistances.Add(added);
                        existing.Add(added);
                    }
                    else if (row.TravelMinutes != value)
                    {
                        row.TravelMinutes = value.Value;
                        row.UpdatedAt = now;
                        row.UpdatedByUserId = _tenant.UserId;
                    }
                }
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InfrastructureTx.Conflict);
        }

        private async Task<ServiceResult?> CheckUniqueAsync(int? id, BuildingInput input)
        {
            if (await _db.Buildings.AnyAsync(b => b.Id != id && b.Code == input.Code))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "A building with this code already exists.", "Code");
            if (await _db.Buildings.AnyAsync(b => b.Id != id && b.Name == input.Name))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "A building with this name already exists.", "Name");
            return null;
        }

        private static void Apply(BuildingInput input, Building building)
        {
            building.Code = input.Code;
            building.Name = input.Name;
            building.Address = input.Address;
            building.Notes = input.Notes;
        }
    }

    /// <summary>
    /// Transactions of the infrastructure services. The institution row is locked (UPDLOCK, HOLDLOCK) so that
    /// uniqueness checks, bulk generation and deactivation rules run one after another inside an institution;
    /// unique indexes remain the final guard.
    /// </summary>
    internal static class InfrastructureTx
    {
        public const string ChangedMeanwhile = "The data was changed by someone else. Reload the page and try again.";

        public static ServiceResult Conflict() => ServiceResult.Fail(ServiceErrorKind.Conflict, ChangedMeanwhile);
        public static ServiceResult<T> Conflict<T>() => ServiceResult<T>.Fail(ServiceErrorKind.Conflict, ChangedMeanwhile);

        public static async Task<T> RunAsync<T>(ApplicationDbContext db, int institutionId, Func<Task<T>> work, Func<T> conflict)
            where T : ServiceResult
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            try
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT 1 FROM [Institutions] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {institutionId}");
                var result = await work();
                if (result.Succeeded) await tx.CommitAsync();
                else
                {
                    await tx.RollbackAsync();
                    db.ChangeTracker.Clear();
                }
                return result;
            }
            catch (Exception ex) when (DbErrors.IsUniqueViolation(ex) || DbErrors.IsConcurrencyConflict(ex))
            {
                try { await tx.RollbackAsync(); } catch (InvalidOperationException) { }
                db.ChangeTracker.Clear();
                return conflict();
            }
        }
    }
}
