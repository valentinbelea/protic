using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Institutions;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Institutions
{
    public interface IInstitutionService
    {
        /// <summary>Platform administrator: all institutions.</summary>
        Task<ServiceResult<IReadOnlyList<InstitutionListItem>>> ListAsync(string? search, bool? isActive);

        /// <summary>Platform administrator, or any active member of the institution.</summary>
        Task<ServiceResult<Institution>> GetAsync(int id);

        /// <summary>Platform administrator: creates an institution without a prior request.</summary>
        Task<ServiceResult<int>> CreateAsync(InstitutionInput input);

        /// <summary>
        /// Platform administrator (all fields) or institution administrator of the active institution
        /// (all fields except the code).
        /// </summary>
        Task<ServiceResult> UpdateAsync(int id, InstitutionInput input);

        /// <summary>Platform administrator: activates or deactivates an institution.</summary>
        Task<ServiceResult> SetActiveAsync(int id, bool isActive);

        /// <summary>Platform administrator: physical delete, only for institutions without associated data.</summary>
        Task<ServiceResult> DeleteAsync(int id);
    }

    public sealed record InstitutionListItem(
        int Id, string Name, string? ShortName, string Code, string City, string County,
        bool IsActive, int MemberCount, int AdminCount, DateTime CreatedAt);

    public class InstitutionService : IInstitutionService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public InstitutionService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        public async Task<ServiceResult<IReadOnlyList<InstitutionListItem>>> ListAsync(string? search, bool? isActive)
        {
            if (!_tenant.IsPlatformAdmin) return ServiceResult<IReadOnlyList<InstitutionListItem>>.Forbidden();

            var query = _db.Institutions.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(i => i.Name.Contains(term) || i.Code.Contains(term)
                                         || (i.ShortName != null && i.ShortName.Contains(term))
                                         || i.City.Contains(term));
            }
            if (isActive != null) query = query.Where(i => i.IsActive == isActive);

            var items = await query
                .OrderBy(i => i.Name)
                .Select(i => new InstitutionListItem(
                    i.Id, i.Name, i.ShortName, i.Code, i.City, i.County, i.IsActive,
                    // Members across institutions: the platform administrator sees every institution.
                    _db.UserInstitutions.IgnoreQueryFilters().Count(m => m.InstitutionId == i.Id && m.IsActive),
                    _db.UserInstitutions.IgnoreQueryFilters().Count(m => m.InstitutionId == i.Id && m.IsActive
                        && m.Roles.Any(r => r.InstitutionRole!.Code == InstitutionRoleCodes.InstitutionAdmin)),
                    i.CreatedAt))
                .ToListAsync();

            return ServiceResult<IReadOnlyList<InstitutionListItem>>.Ok(items);
        }

        public async Task<ServiceResult<Institution>> GetAsync(int id)
        {
            var canRead = _tenant.IsPlatformAdmin || _tenant.Memberships.Any(m => m.InstitutionId == id);
            if (!canRead) return ServiceResult<Institution>.Forbidden();

            var institution = await _db.Institutions.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id);
            return institution == null ? ServiceResult<Institution>.NotFound() : ServiceResult<Institution>.Ok(institution);
        }

        public async Task<ServiceResult<int>> CreateAsync(InstitutionInput input)
        {
            if (!_tenant.IsPlatformAdmin) return ServiceResult<int>.Forbidden();

            input.Normalize();
            if (await _db.Institutions.AnyAsync(i => i.Code == input.Code))
            {
                return ServiceResult<int>.Fail(ServiceErrorKind.Validation, "An institution with this code already exists.", nameof(InstitutionInput.Code));
            }

            var institution = new Institution
            {
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedByUserId = _tenant.UserId
            };
            input.CopyTo(institution);
            _db.Institutions.Add(institution);

            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
            {
                return ServiceResult<int>.Fail(ServiceErrorKind.Validation, "An institution with this code already exists.", nameof(InstitutionInput.Code));
            }

            return ServiceResult<int>.Ok(institution.Id);
        }

        public async Task<ServiceResult> UpdateAsync(int id, InstitutionInput input)
        {
            if (!InstitutionAccess.CanManage(_tenant, id)) return ServiceResult.Forbidden();

            var institution = await _db.Institutions.FirstOrDefaultAsync(i => i.Id == id);
            if (institution == null) return ServiceResult.NotFound();

            input.Normalize();
            if (!_tenant.IsPlatformAdmin)
            {
                // Institution administrators cannot change the unique code.
                input.Code = institution.Code;
            }
            else if (input.Code != institution.Code
                     && await _db.Institutions.AnyAsync(i => i.Code == input.Code && i.Id != id))
            {
                return ServiceResult.Fail(ServiceErrorKind.Validation, "An institution with this code already exists.", nameof(InstitutionInput.Code));
            }

            input.CopyTo(institution);
            institution.UpdatedAt = DateTime.UtcNow;
            institution.UpdatedByUserId = _tenant.UserId;

            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
            {
                return ServiceResult.Fail(ServiceErrorKind.Validation, "An institution with this code already exists.", nameof(InstitutionInput.Code));
            }
            return ServiceResult.Ok();
        }

        public async Task<ServiceResult> SetActiveAsync(int id, bool isActive)
        {
            if (!_tenant.IsPlatformAdmin) return ServiceResult.Forbidden();

            var institution = await _db.Institutions.FirstOrDefaultAsync(i => i.Id == id);
            if (institution == null) return ServiceResult.NotFound();
            if (institution.IsActive == isActive) return ServiceResult.Ok();

            institution.IsActive = isActive;
            institution.UpdatedAt = DateTime.UtcNow;
            institution.UpdatedByUserId = _tenant.UserId;
            await _db.SaveChangesAsync();
            return ServiceResult.Ok();
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            if (!_tenant.IsPlatformAdmin) return ServiceResult.Forbidden();

            var institution = await _db.Institutions.FirstOrDefaultAsync(i => i.Id == id);
            if (institution == null) return ServiceResult.NotFound();

            var hasData = await _db.UserInstitutions.IgnoreQueryFilters().AnyAsync(m => m.InstitutionId == id)
                          || await _db.InstitutionRequests.AnyAsync(r => r.InstitutionId == id);
            if (hasData)
            {
                return ServiceResult.Fail(ServiceErrorKind.Conflict,
                    "The institution has associated data and cannot be deleted. Deactivate it instead.");
            }

            _db.Institutions.Remove(institution);
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Data was associated in the meantime (foreign keys are restrictive).
                return ServiceResult.Fail(ServiceErrorKind.Conflict,
                    "The institution has associated data and cannot be deleted. Deactivate it instead.");
            }
            return ServiceResult.Ok();
        }
    }
}
