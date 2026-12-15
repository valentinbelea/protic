using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Data.Configurations.Subjects;
using DocumentPortal.Models.Subjects;
using DocumentPortal.Services.Institutions;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Subjects;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Subjects
{
    public sealed record ActivityTypeListItem(
        int Id, string Code, string Name, string Abbreviation, string? Description, bool IsSystem, bool IsActive,
        int DisplayOrder, int Subjects);

    public interface IActivityTypeService
    {
        SubjectPermissions Permissions { get; }

        /// <summary>System types and the active institution's own types, with the institution's subject counts.</summary>
        Task<ServiceResult<IReadOnlyList<ActivityTypeListItem>>> ListAsync();
        /// <summary>Types visible in the institution (system + own); active ones first.</summary>
        Task<IReadOnlyList<ActivityType>> ListVisibleAsync();
        Task<ServiceResult<ActivityType>> GetAsync(int id);

        // Own types of the active institution. System types are read only here.
        Task<ServiceResult<int>> CreateAsync(ActivityTypeInput input);
        Task<ServiceResult> UpdateAsync(int id, ActivityTypeInput input, byte[]? rowVersion);
        Task<ServiceResult> ActivateAsync(int id);
        /// <summary>Refused while an active subject would be left without an active activity type.</summary>
        Task<ServiceResult> DeactivateAsync(int id);
        /// <summary>Only own types not used by any subject.</summary>
        Task<ServiceResult> DeleteAsync(int id);

        // System types (platform administrator).
        Task<ServiceResult<IReadOnlyList<ActivityTypeListItem>>> ListSystemAsync();
        Task<ServiceResult<int>> CreateSystemAsync(ActivityTypeInput input);
        Task<ServiceResult> UpdateSystemAsync(int id, ActivityTypeInput input, byte[]? rowVersion);
        /// <summary>Refused while an active subject of any institution would be left without an active activity type.</summary>
        Task<ServiceResult> SetSystemActiveAsync(int id, bool isActive);
    }

    public class ActivityTypeService : IActivityTypeService
    {
        private const string LastActiveType =
            "Some active subjects have no other active activity type. Give them another activity type or deactivate them first.";

        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public ActivityTypeService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        public SubjectPermissions Permissions => SubjectPermissions.For(_tenant);

        public async Task<ServiceResult<IReadOnlyList<ActivityTypeListItem>>> ListAsync()
        {
            if (!Permissions.CanView) return ServiceResult<IReadOnlyList<ActivityTypeListItem>>.Forbidden();
            var items = await _db.ActivityTypes.AsNoTracking()
                .OrderBy(t => t.DisplayOrder).ThenBy(t => t.Name)
                .Select(t => new ActivityTypeListItem(t.Id, t.Code, t.Name, t.Abbreviation, t.Description, t.IsSystem, t.IsActive,
                    t.DisplayOrder, _db.SubjectActivityTypes.Count(a => a.ActivityTypeId == t.Id)))
                .ToListAsync();
            return ServiceResult<IReadOnlyList<ActivityTypeListItem>>.Ok(items);
        }

        public async Task<IReadOnlyList<ActivityType>> ListVisibleAsync() =>
            await _db.ActivityTypes.AsNoTracking()
                .OrderByDescending(t => t.IsActive).ThenBy(t => t.DisplayOrder).ThenBy(t => t.Name).ToListAsync();

        public async Task<ServiceResult<ActivityType>> GetAsync(int id)
        {
            if (!Permissions.CanView && !Permissions.CanManageSystemTypes) return ServiceResult<ActivityType>.Forbidden();
            var type = Permissions.CanView
                ? await _db.ActivityTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id)
                : await _db.ActivityTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id && t.IsSystem);
            return type == null ? ServiceResult<ActivityType>.NotFound() : ServiceResult<ActivityType>.Ok(type);
        }

        public async Task<ServiceResult<int>> CreateAsync(ActivityTypeInput input)
        {
            if (!Permissions.CanManageSubjects) return ServiceResult<int>.Forbidden();
            input.Normalize();
            var institutionId = _tenant.InstitutionId!.Value;
            return await InstitutionTx.RunAsync(_db, institutionId, async () =>
            {
                _db.ChangeTracker.Clear(); // start from the database state, not from entities tracked earlier
                var conflict = await CheckOwnAsync(null, input);
                if (conflict != null) return ServiceResult<int>.From(conflict);
                var type = new ActivityType
                {
                    InstitutionId = institutionId, IsSystem = false, CreatedAt = DateTime.UtcNow, CreatedByUserId = _tenant.UserId,
                    DisplayOrder = input.DisplayOrder ?? await NextOrderAsync()
                };
                Apply(input, type);
                _db.ActivityTypes.Add(type);
                await _db.SaveChangesAsync();
                return ServiceResult<int>.Ok(type.Id);
            }, InstitutionTx.Conflict<int>);
        }

        public async Task<ServiceResult> UpdateAsync(int id, ActivityTypeInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManageSubjects) return ServiceResult.Forbidden();
            input.Normalize();
            return await InstitutionTx.RunAsync(_db, _tenant.InstitutionId!.Value, async () =>
            {
                _db.ChangeTracker.Clear(); // start from the database state, not from entities tracked earlier
                var type = await _db.ActivityTypes.FirstOrDefaultAsync(t => t.Id == id);
                if (type == null) return ServiceResult.NotFound();
                if (type.IsSystem) return SystemReadOnly();
                if (rowVersion != null && !rowVersion.SequenceEqual(type.RowVersion)) return InstitutionTx.Conflict();
                var conflict = await CheckOwnAsync(id, input);
                if (conflict != null) return conflict;
                Apply(input, type);
                if (input.DisplayOrder != null) type.DisplayOrder = input.DisplayOrder.Value;
                type.UpdatedAt = DateTime.UtcNow;
                type.UpdatedByUserId = _tenant.UserId;
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        public Task<ServiceResult> ActivateAsync(int id) => SetOwnActiveAsync(id, true);

        public Task<ServiceResult> DeactivateAsync(int id) => SetOwnActiveAsync(id, false);

        private async Task<ServiceResult> SetOwnActiveAsync(int id, bool isActive)
        {
            if (!Permissions.CanManageSubjects) return ServiceResult.Forbidden();
            return await InstitutionTx.RunAsync(_db, _tenant.InstitutionId!.Value, async () =>
            {
                _db.ChangeTracker.Clear(); // start from the database state, not from entities tracked earlier
                var type = await _db.ActivityTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);
                if (type == null) return ServiceResult.NotFound();
                if (type.IsSystem) return SystemReadOnly();
                if (!isActive && await LeavesSubjectWithoutTypeAsync(_db.Subjects, _db.SubjectActivityTypes, id))
                    return ServiceResult.Fail(ServiceErrorKind.Conflict, LastActiveType);
                await _db.ActivityTypes.Where(t => t.Id == id && !t.IsSystem)
                    .ExecuteUpdateAsync(s => s.SetProperty(t => t.IsActive, isActive)
                        .SetProperty(t => t.UpdatedAt, DateTime.UtcNow).SetProperty(t => t.UpdatedByUserId, _tenant.UserId));
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        /// <summary>True when an active subject has the type as its only active activity type.</summary>
        private static Task<bool> LeavesSubjectWithoutTypeAsync(IQueryable<Subject> subjects, IQueryable<SubjectActivityType> links, int typeId) =>
            subjects.AnyAsync(s => s.IsActive
                                   && links.Any(a => a.SubjectId == s.Id && a.ActivityTypeId == typeId)
                                   && !links.Any(a => a.SubjectId == s.Id && a.ActivityTypeId != typeId && a.ActivityType!.IsActive));

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            if (!Permissions.CanManageSubjects) return ServiceResult.Forbidden();
            _db.ChangeTracker.Clear();
            var type = await _db.ActivityTypes.FirstOrDefaultAsync(t => t.Id == id);
            if (type == null) return ServiceResult.NotFound();
            if (type.IsSystem) return SystemReadOnly();
            const string used = "The activity type is used by subjects and cannot be deleted. Deactivate it instead.";
            if (await _db.SubjectActivityTypes.AnyAsync(a => a.ActivityTypeId == id)) return ServiceResult.Fail(ServiceErrorKind.Conflict, used);
            _db.ActivityTypes.Remove(type);
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return InstitutionTx.Conflict();
            }
            catch (DbUpdateException)
            {
                return ServiceResult.Fail(ServiceErrorKind.Conflict, used);
            }
            return ServiceResult.Ok();
        }

        // ---- System types (platform administrator) ----

        public async Task<ServiceResult<IReadOnlyList<ActivityTypeListItem>>> ListSystemAsync()
        {
            if (!Permissions.CanManageSystemTypes) return ServiceResult<IReadOnlyList<ActivityTypeListItem>>.Forbidden();
            var items = await _db.ActivityTypes.IgnoreQueryFilters().AsNoTracking()
                .Where(t => t.IsSystem)
                .OrderBy(t => t.DisplayOrder).ThenBy(t => t.Name)
                .Select(t => new ActivityTypeListItem(t.Id, t.Code, t.Name, t.Abbreviation, t.Description, true, t.IsActive, t.DisplayOrder,
                    _db.SubjectActivityTypes.IgnoreQueryFilters().Count(a => a.ActivityTypeId == t.Id)))
                .ToListAsync();
            return ServiceResult<IReadOnlyList<ActivityTypeListItem>>.Ok(items);
        }

        public async Task<ServiceResult<int>> CreateSystemAsync(ActivityTypeInput input)
        {
            if (!Permissions.CanManageSystemTypes) return ServiceResult<int>.Forbidden();
            input.Normalize();
            var conflict = await CheckSystemAsync(null, input);
            if (conflict != null) return ServiceResult<int>.From(conflict);

            var order = input.DisplayOrder
                        ?? Math.Min((await _db.ActivityTypes.IgnoreQueryFilters().Where(t => t.IsSystem).MaxAsync(t => (int?)t.DisplayOrder) ?? 0) + 10,
                            SubjectLimits.MaxDisplayOrder);
            var type = new ActivityType { IsSystem = true, DisplayOrder = order, CreatedAt = DateTime.UtcNow, CreatedByUserId = _tenant.UserId };
            Apply(input, type);
            _db.ActivityTypes.Add(type);
            using (_db.BeginPlatformScope())
            {
                try { await _db.SaveChangesAsync(); }
                catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
                {
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, "An activity type with this code already exists.", "Code");
                }
            }
            return ServiceResult<int>.Ok(type.Id);
        }

        public async Task<ServiceResult> UpdateSystemAsync(int id, ActivityTypeInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManageSystemTypes) return ServiceResult.Forbidden();
            input.Normalize();
            _db.ChangeTracker.Clear();
            var type = await _db.ActivityTypes.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Id == id && t.IsSystem);
            if (type == null) return ServiceResult.NotFound();
            if (rowVersion != null && !rowVersion.SequenceEqual(type.RowVersion)) return InstitutionTx.Conflict();
            if (type.Code == ActivityType.Theory && input.Code != ActivityType.Theory)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The code of this system type cannot be changed.", "Code");
            var conflict = await CheckSystemAsync(id, input);
            if (conflict != null) return conflict;

            Apply(input, type);
            if (input.DisplayOrder != null) type.DisplayOrder = input.DisplayOrder.Value;
            type.UpdatedAt = DateTime.UtcNow;
            type.UpdatedByUserId = _tenant.UserId;
            using (_db.BeginPlatformScope())
            {
                try { await _db.SaveChangesAsync(); }
                catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex) || DbErrors.IsConcurrencyConflict(ex))
                {
                    return InstitutionTx.Conflict();
                }
            }
            return ServiceResult.Ok();
        }

        public async Task<ServiceResult> SetSystemActiveAsync(int id, bool isActive)
        {
            if (!Permissions.CanManageSystemTypes) return ServiceResult.Forbidden();
            var type = await _db.ActivityTypes.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(t => t.Id == id && t.IsSystem);
            if (type == null) return ServiceResult.NotFound();
            if (!isActive && type.Code == ActivityType.Theory)
                return ServiceResult.Fail(ServiceErrorKind.Conflict, "This system type is the default activity type and cannot be deactivated.");
            if (!isActive && await LeavesSubjectWithoutTypeAsync(_db.Subjects.IgnoreQueryFilters(),
                    _db.SubjectActivityTypes.IgnoreQueryFilters(), id))
                return ServiceResult.Fail(ServiceErrorKind.Conflict, LastActiveType);
            await _db.ActivityTypes.IgnoreQueryFilters().Where(t => t.Id == id && t.IsSystem)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.IsActive, isActive)
                    .SetProperty(t => t.UpdatedAt, DateTime.UtcNow).SetProperty(t => t.UpdatedByUserId, _tenant.UserId));
            return ServiceResult.Ok();
        }

        private static ServiceResult SystemReadOnly() =>
            ServiceResult.Fail(ServiceErrorKind.Forbidden, "System activity types can only be changed by the platform administrator.");

        private async Task<int> NextOrderAsync()
        {
            var max = await _db.ActivityTypes.MaxAsync(t => (int?)t.DisplayOrder) ?? 0;
            return Math.Min(max + 10, SubjectLimits.MaxDisplayOrder);
        }

        /// <summary>Own codes are unique in the institution and different from every system code; names are unique among visible types.</summary>
        private async Task<ServiceResult?> CheckOwnAsync(int? id, ActivityTypeInput input)
        {
            if (await _db.ActivityTypes.AnyAsync(t => t.Id != id && t.IsSystem && t.Code == input.Code))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "This code belongs to a system activity type. Choose another code.", "Code");
            if (await _db.ActivityTypes.AnyAsync(t => t.Id != id && !t.IsSystem && t.Code == input.Code))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "An activity type with this code already exists.", "Code");
            if (await _db.ActivityTypes.AnyAsync(t => t.Id != id && t.Name == input.Name))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "An activity type with this name already exists.", "Name");
            return null;
        }

        /// <summary>System codes are unique and must not collide with an own code of any institution.</summary>
        private async Task<ServiceResult?> CheckSystemAsync(int? id, ActivityTypeInput input)
        {
            if (await _db.ActivityTypes.IgnoreQueryFilters().AnyAsync(t => t.Id != id && t.Code == input.Code))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "An activity type with this code already exists.", "Code");
            if (await _db.ActivityTypes.IgnoreQueryFilters().AnyAsync(t => t.Id != id && t.IsSystem && t.Name == input.Name))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "An activity type with this name already exists.", "Name");
            return null;
        }

        private static void Apply(ActivityTypeInput input, ActivityType type)
        {
            type.Code = input.Code;
            type.Name = input.Name;
            type.Abbreviation = input.Abbreviation;
            type.Description = input.Description;
        }
    }
}
