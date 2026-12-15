using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Services.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Institutions
{
    /// <summary>
    /// Members and roles of an institution. Callable by the platform administrator for any institution
    /// and by an institution administrator for the active institution only. Institution roles are taken
    /// from the InstitutionRoles catalog, so the global role "Admin" can never be granted here.
    /// </summary>
    public interface IInstitutionMembershipService
    {
        Task<IReadOnlyList<InstitutionRole>> GetRolesAsync();
        Task<ServiceResult<IReadOnlyList<InstitutionMemberItem>>> GetMembersAsync(int institutionId);
        Task<ServiceResult<InstitutionMemberItem>> GetMemberAsync(int institutionId, int membershipId);
        Task<ServiceResult> AddMemberAsync(int institutionId, string username, IEnumerable<string> roleCodes);
        Task<ServiceResult> UpdateRolesAsync(int institutionId, int membershipId, IEnumerable<string> roleCodes);
        Task<ServiceResult> SetActiveAsync(int institutionId, int membershipId, bool isActive);
        Task<ServiceResult> RemoveAsync(int institutionId, int membershipId);

        /// <summary>True if removing the user would leave an active institution without an active administrator.</summary>
        Task<bool> IsLastActiveAdminAsync(int userId);
    }

    public sealed record InstitutionMemberItem(
        int MembershipId, int UserId, string Username, bool IsActive, bool IsDefault,
        IReadOnlyList<string> Roles, DateTime CreatedAt);

    public class InstitutionMembershipService : IInstitutionMembershipService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public InstitutionMembershipService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        public async Task<IReadOnlyList<InstitutionRole>> GetRolesAsync() =>
            await _db.InstitutionRoles.AsNoTracking().OrderBy(r => r.SortOrder).ToListAsync();

        /// <summary>
        /// Memberships of the institution. For the active institution the global tenant filter applies;
        /// any other institution is reachable only after CanManage confirmed a platform administrator.
        /// </summary>
        private IQueryable<UserInstitution> Members(int institutionId) =>
            (InstitutionAccess.IsActiveInstitution(_tenant, institutionId)
                ? _db.UserInstitutions
                : _db.UserInstitutions.IgnoreQueryFilters())
            .Where(m => m.InstitutionId == institutionId);

        private IDisposable? WriteScope(int institutionId) =>
            InstitutionAccess.IsActiveInstitution(_tenant, institutionId) ? null : _db.BeginPlatformScope();

        public async Task<ServiceResult<IReadOnlyList<InstitutionMemberItem>>> GetMembersAsync(int institutionId)
        {
            if (!InstitutionAccess.CanManage(_tenant, institutionId)) return ServiceResult<IReadOnlyList<InstitutionMemberItem>>.Forbidden();
            if (!await _db.Institutions.AnyAsync(i => i.Id == institutionId)) return ServiceResult<IReadOnlyList<InstitutionMemberItem>>.NotFound();

            var rows = await Members(institutionId).AsNoTracking()
                .OrderByDescending(m => m.IsActive).ThenBy(m => m.User!.Username)
                .Select(m => new
                {
                    m.Id, m.UserId, m.User!.Username, m.IsActive, m.IsDefault, m.CreatedAt,
                    Roles = m.Roles.OrderBy(r => r.InstitutionRole!.SortOrder).Select(r => r.InstitutionRole!.Code).ToList()
                })
                .ToListAsync();

            IReadOnlyList<InstitutionMemberItem> items = rows
                .Select(r => new InstitutionMemberItem(r.Id, r.UserId, r.Username, r.IsActive, r.IsDefault, r.Roles, r.CreatedAt))
                .ToList();
            return ServiceResult<IReadOnlyList<InstitutionMemberItem>>.Ok(items);
        }

        public async Task<ServiceResult<InstitutionMemberItem>> GetMemberAsync(int institutionId, int membershipId)
        {
            var all = await GetMembersAsync(institutionId);
            if (!all.Succeeded) return ServiceResult<InstitutionMemberItem>.From(all);
            var item = all.Value!.FirstOrDefault(m => m.MembershipId == membershipId);
            return item == null ? ServiceResult<InstitutionMemberItem>.NotFound() : ServiceResult<InstitutionMemberItem>.Ok(item);
        }

        public async Task<ServiceResult> AddMemberAsync(int institutionId, string username, IEnumerable<string> roleCodes)
        {
            if (!InstitutionAccess.CanManage(_tenant, institutionId)) return ServiceResult.Forbidden();
            if (!await _db.Institutions.AnyAsync(i => i.Id == institutionId)) return ServiceResult.NotFound();

            username = username?.Trim() ?? string.Empty;
            if (username.Length == 0)
            {
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The user name is required.", "Username");
            }
            var roleIds = await ResolveRoleIdsAsync(roleCodes);
            if (roleIds == null) return ServiceResult.Fail(ServiceErrorKind.Validation, "Select at least one valid role.", "Roles");

            var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Username == username);
            if (user == null)
            {
                return ServiceResult.Fail(ServiceErrorKind.Validation, "No user with this user name exists.", "Username");
            }

            var now = DateTime.UtcNow;
            using var scope = WriteScope(institutionId);

            var existing = await Members(institutionId).Include(m => m.Roles).FirstOrDefaultAsync(m => m.UserId == user.Id);
            if (existing != null)
            {
                if (existing.IsActive)
                {
                    return ServiceResult.Fail(ServiceErrorKind.Validation, "The user is already a member of this institution.", "Username");
                }
                // Re-activate a previous membership with the new roles.
                existing.IsActive = true;
                existing.UpdatedAt = now;
                existing.UpdatedByUserId = _tenant.UserId;
                ReplaceRoles(existing, roleIds, now);
            }
            else
            {
                var membership = new UserInstitution
                {
                    UserId = user.Id,
                    InstitutionId = institutionId,
                    IsActive = true,
                    IsDefault = false,
                    CreatedAt = now,
                    CreatedByUserId = _tenant.UserId
                };
                ReplaceRoles(membership, roleIds, now);
                _db.UserInstitutions.Add(membership);
            }

            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
            {
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The user is already a member of this institution.", "Username");
            }
            return ServiceResult.Ok();
        }

        public Task<ServiceResult> UpdateRolesAsync(int institutionId, int membershipId, IEnumerable<string> roleCodes) =>
            ChangeMembershipAsync(institutionId, membershipId, async (membership, now) =>
            {
                var roleIds = await ResolveRoleIdsAsync(roleCodes);
                if (roleIds == null) return ServiceResult.Fail(ServiceErrorKind.Validation, "Select at least one valid role.", "Roles");
                ReplaceRoles(membership, roleIds, now);
                return null;
            });

        public Task<ServiceResult> SetActiveAsync(int institutionId, int membershipId, bool isActive) =>
            ChangeMembershipAsync(institutionId, membershipId, (membership, now) =>
            {
                membership.IsActive = isActive;
                if (!isActive) membership.IsDefault = false;
                return Task.FromResult<ServiceResult?>(null);
            });

        public Task<ServiceResult> RemoveAsync(int institutionId, int membershipId) =>
            ChangeMembershipAsync(institutionId, membershipId, (membership, now) =>
            {
                _db.UserInstitutions.Remove(membership); // roles are removed by cascade
                return Task.FromResult<ServiceResult?>(null);
            });

        /// <summary>
        /// Applies a change to one membership inside a serializable transaction and refuses it when the
        /// institution is active and would be left without any active administrator.
        /// </summary>
        private async Task<ServiceResult> ChangeMembershipAsync(
            int institutionId, int membershipId, Func<UserInstitution, DateTime, Task<ServiceResult?>> change)
        {
            if (!InstitutionAccess.CanManage(_tenant, institutionId)) return ServiceResult.Forbidden();

            var now = DateTime.UtcNow;
            using var scope = WriteScope(institutionId);
            try
            {
                await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

                var membership = await Members(institutionId).Include(m => m.Roles)
                    .FirstOrDefaultAsync(m => m.Id == membershipId);
                if (membership == null) return ServiceResult.NotFound();

                var adminRoleId = await AdminRoleIdAsync();
                var wasActiveAdmin = membership.IsActive && membership.Roles.Any(r => r.InstitutionRoleId == adminRoleId);

                var error = await change(membership, now);
                if (error != null)
                {
                    _db.ChangeTracker.Clear();
                    return error;
                }

                var isRemoved = _db.Entry(membership).State == EntityState.Deleted;
                var staysActiveAdmin = !isRemoved && membership.IsActive && membership.Roles.Any(r => r.InstitutionRoleId == adminRoleId);

                if (wasActiveAdmin && !staysActiveAdmin)
                {
                    var institutionActive = await _db.Institutions.Where(i => i.Id == institutionId).Select(i => i.IsActive).FirstAsync();
                    var otherAdmins = await Members(institutionId).CountAsync(m => m.Id != membershipId && m.IsActive
                        && m.Roles.Any(r => r.InstitutionRoleId == adminRoleId));
                    if (institutionActive && otherAdmins == 0)
                    {
                        _db.ChangeTracker.Clear();
                        return ServiceResult.Fail(ServiceErrorKind.Conflict,
                            "The last active administrator of an active institution cannot be removed or deactivated.");
                    }
                }

                if (!isRemoved)
                {
                    membership.UpdatedAt = now;
                    membership.UpdatedByUserId = _tenant.UserId;
                }
                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return ServiceResult.Ok();
            }
            catch (Exception ex) when (DbErrors.IsConcurrencyConflict(ex))
            {
                _db.ChangeTracker.Clear();
                return ServiceResult.Fail(ServiceErrorKind.Conflict,
                    "The members were changed at the same time by someone else. Reload the page and try again.");
            }
        }

        public async Task<bool> IsLastActiveAdminAsync(int userId)
        {
            var adminRoleId = await AdminRoleIdAsync();
            return await _db.UserInstitutions.IgnoreQueryFilters()
                .Where(m => m.UserId == userId && m.IsActive && m.Institution!.IsActive
                            && m.Roles.Any(r => r.InstitutionRoleId == adminRoleId))
                .AnyAsync(m => !_db.UserInstitutions.IgnoreQueryFilters().Any(o =>
                    o.InstitutionId == m.InstitutionId && o.Id != m.Id && o.IsActive
                    && o.Roles.Any(r => r.InstitutionRoleId == adminRoleId)));
        }

        private async Task<int> AdminRoleIdAsync() =>
            await _db.InstitutionRoles.Where(r => r.Code == InstitutionRoleCodes.InstitutionAdmin).Select(r => r.Id).SingleAsync();

        /// <summary>Role ids for the given codes; null if none is given or an unknown code is posted.</summary>
        private async Task<List<int>?> ResolveRoleIdsAsync(IEnumerable<string> roleCodes)
        {
            var codes = (roleCodes ?? Enumerable.Empty<string>())
                .Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()).Distinct(StringComparer.Ordinal).ToList();
            if (codes.Count == 0) return null;

            var roles = await _db.InstitutionRoles.AsNoTracking().Where(r => codes.Contains(r.Code)).ToListAsync();
            return roles.Count == codes.Count ? roles.Select(r => r.Id).ToList() : null;
        }

        private void ReplaceRoles(UserInstitution membership, List<int> roleIds, DateTime now)
        {
            foreach (var role in membership.Roles.Where(r => !roleIds.Contains(r.InstitutionRoleId)).ToList())
            {
                membership.Roles.Remove(role);
            }
            foreach (var roleId in roleIds.Where(id => membership.Roles.All(r => r.InstitutionRoleId != id)))
            {
                membership.Roles.Add(new UserInstitutionRole
                {
                    InstitutionRoleId = roleId,
                    AssignedAt = now,
                    AssignedByUserId = _tenant.UserId
                });
            }
        }
    }
}
