using System;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.Structure;
using DocumentPortal.Services.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Structure
{
    /// <summary>Common plumbing of the education-structure services (rights, audit, order, transactions).</summary>
    public abstract class StructureServiceBase
    {
        protected readonly ApplicationDbContext Db;
        protected readonly ITenantContext Tenant;

        protected StructureServiceBase(ApplicationDbContext db, ITenantContext tenant)
        {
            Db = db;
            Tenant = tenant;
        }

        public StructurePermissions Permissions => StructurePermissions.For(Tenant);

        protected int InstitutionId => Tenant.InstitutionId!.Value;

        /// <summary>Order step left between generated items, so an item can be placed between two others.</summary>
        public const int OrderStep = 10;

        protected Task<T> InTx<T>(Func<Task<T>> work, Func<T> conflict) where T : ServiceResult =>
            InstitutionTx.RunAsync(Db, InstitutionId, work, conflict);

        protected void Created(StructureEntity entity, int? displayOrder, int nextOrder)
        {
            entity.InstitutionId = InstitutionId;
            entity.DisplayOrder = displayOrder ?? nextOrder;
            entity.IsActive = true;
            entity.CreatedAt = DateTime.UtcNow;
            entity.CreatedByUserId = Tenant.UserId;
        }

        protected void Updated(StructureEntity entity)
        {
            entity.UpdatedAt = DateTime.UtcNow;
            entity.UpdatedByUserId = Tenant.UserId;
        }

        /// <summary>Order after the last item (step 10), capped at the maximum order.</summary>
        protected static async Task<int> NextOrderAsync<T>(IQueryable<T> items) where T : StructureEntity
        {
            var max = await items.MaxAsync(i => (int?)i.DisplayOrder) ?? 0;
            return Math.Min(max + OrderStep, Data.Configurations.Structure.StructureLimits.MaxDisplayOrder);
        }

        protected static bool Stale(byte[]? rowVersion, StructureEntity entity) =>
            rowVersion != null && !rowVersion.SequenceEqual(entity.RowVersion);

        /// <summary>Sets IsActive (and the audit columns) on the items of the query, set-based.</summary>
        protected Task<int> SetActiveAsync<T>(IQueryable<T> items, bool isActive) where T : StructureEntity
        {
            var now = DateTime.UtcNow;
            var userId = Tenant.UserId;
            return items.ExecuteUpdateAsync(s => s.SetProperty(i => i.IsActive, isActive)
                .SetProperty(i => i.UpdatedAt, now).SetProperty(i => i.UpdatedByUserId, userId));
        }

        protected static ServiceResult DuplicateCode() =>
            ServiceResult.Fail(ServiceErrorKind.Validation, "An item with this code already exists.", "Code");

        protected static ServiceResult DuplicateName() =>
            ServiceResult.Fail(ServiceErrorKind.Validation, "An item with this name already exists.", "Name");

        protected static ServiceResult InUse() =>
            ServiceResult.Fail(ServiceErrorKind.Conflict, "The item is used and cannot be deleted. Deactivate it instead.");

        /// <summary>Delete guarded by the database: a restrictive foreign key (later stages) turns into a clear message.</summary>
        protected async Task<ServiceResult> RemoveAsync(object entity)
        {
            Db.Remove(entity);
            try
            {
                await Db.SaveChangesAsync();
                return ServiceResult.Ok();
            }
            catch (DbUpdateException)
            {
                Db.ChangeTracker.Clear();
                return InUse();
            }
        }
    }
}
