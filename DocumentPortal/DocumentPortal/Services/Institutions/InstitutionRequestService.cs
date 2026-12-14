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
    public interface IInstitutionRequestService
    {
        // --- Requesting user ---
        Task<IReadOnlyList<InstitutionRequest>> GetMineAsync();
        /// <summary>The requesting user or a platform administrator.</summary>
        Task<ServiceResult<InstitutionRequest>> GetAsync(int id);
        Task<ServiceResult<int>> CreateAsync(InstitutionInput input, int? previousRequestId = null);
        /// <summary>Only Pending requests of the current user; rowVersion detects concurrent review.</summary>
        Task<ServiceResult> UpdateAsync(int id, InstitutionInput input, byte[] rowVersion);
        Task<ServiceResult> CancelAsync(int id);
        /// <summary>Data of a rejected request of the current user, to start a new request from it.</summary>
        Task<ServiceResult<InstitutionInput>> GetResubmitInputAsync(int rejectedRequestId);

        // --- Platform administrator ---
        Task<ServiceResult<IReadOnlyList<InstitutionRequestListItem>>> ListAsync(InstitutionRequestStatus? status);
        Task<IReadOnlyDictionary<InstitutionRequestStatus, int>> CountByStatusAsync();
        Task<int> CountPendingAsync();
        /// <summary>An institution with this code already exists (approval would be refused).</summary>
        Task<bool> IsCodeRegisteredAsync(string code);
        /// <summary>
        /// Creates the institution, makes the requester its administrator and marks the request approved,
        /// in one transaction. Safe against concurrent approvals.
        /// </summary>
        Task<ServiceResult<int>> ApproveAsync(int id, string? notes);
        Task<ServiceResult> RejectAsync(int id, string notes);
    }

    public sealed record InstitutionRequestListItem(
        int Id, string Name, string Code, string City, string County, string RequestedBy,
        DateTime RequestedAt, InstitutionRequestStatus Status, DateTime? ReviewedAt, string? ReviewNotes,
        int? InstitutionId, bool CodeAlreadyRegistered);

    public class InstitutionRequestService : IInstitutionRequestService
    {
        public const int ReviewNotesMaxLength = 1000;

        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public InstitutionRequestService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        // ------------------------------------------------------------------ requesting user

        public async Task<IReadOnlyList<InstitutionRequest>> GetMineAsync()
        {
            if (_tenant.UserId == null) return Array.Empty<InstitutionRequest>();
            return await _db.InstitutionRequests.AsNoTracking()
                .Where(r => r.RequestedByUserId == _tenant.UserId)
                .OrderByDescending(r => r.RequestedAt).ThenByDescending(r => r.Id)
                .ToListAsync();
        }

        public async Task<ServiceResult<InstitutionRequest>> GetAsync(int id)
        {
            if (_tenant.UserId == null) return ServiceResult<InstitutionRequest>.Forbidden();
            var request = await _db.InstitutionRequests.AsNoTracking()
                .Include(r => r.RequestedBy)
                .FirstOrDefaultAsync(r => r.Id == id);
            if (request == null) return ServiceResult<InstitutionRequest>.NotFound();
            if (request.RequestedByUserId != _tenant.UserId && !_tenant.IsPlatformAdmin)
            {
                return ServiceResult<InstitutionRequest>.NotFound(); // do not reveal other users' requests
            }
            return ServiceResult<InstitutionRequest>.Ok(request);
        }

        public async Task<ServiceResult<int>> CreateAsync(InstitutionInput input, int? previousRequestId = null)
        {
            if (_tenant.UserId == null) return ServiceResult<int>.Forbidden();
            input.Normalize();

            if (previousRequestId != null)
            {
                var previous = await _db.InstitutionRequests.AsNoTracking()
                    .FirstOrDefaultAsync(r => r.Id == previousRequestId && r.RequestedByUserId == _tenant.UserId);
                if (previous == null || previous.Status != InstitutionRequestStatus.Rejected)
                {
                    previousRequestId = null; // only a rejected request of the same user can be the origin
                }
            }

            var validation = await ValidateCodeAsync(input.Code, excludeRequestId: null);
            if (validation != null) return ServiceResult<int>.From(validation);

            var request = new InstitutionRequest
            {
                RequestedByUserId = _tenant.UserId.Value,
                RequestedAt = DateTime.UtcNow,
                Status = InstitutionRequestStatus.Pending,
                PreviousRequestId = previousRequestId
            };
            input.CopyTo(request);
            _db.InstitutionRequests.Add(request);
            await _db.SaveChangesAsync();
            return ServiceResult<int>.Ok(request.Id);
        }

        public async Task<ServiceResult> UpdateAsync(int id, InstitutionInput input, byte[] rowVersion)
        {
            if (_tenant.UserId == null) return ServiceResult.Forbidden();
            var request = await _db.InstitutionRequests
                .FirstOrDefaultAsync(r => r.Id == id && r.RequestedByUserId == _tenant.UserId);
            if (request == null) return ServiceResult.NotFound();
            if (request.Status != InstitutionRequestStatus.Pending)
            {
                return ServiceResult.Fail(ServiceErrorKind.Conflict, "Only pending requests can be changed.");
            }

            input.Normalize();
            var validation = await ValidateCodeAsync(input.Code, excludeRequestId: id);
            if (validation != null) return validation;

            // Optimistic concurrency: the request must still be the version the user edited.
            _db.Entry(request).Property(r => r.RowVersion).OriginalValue = rowVersion;
            input.CopyTo(request);
            request.UpdatedAt = DateTime.UtcNow;

            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult.Fail(ServiceErrorKind.Conflict,
                    "The request was changed in the meantime (for example it was reviewed). Reload the page and try again.");
            }
            return ServiceResult.Ok();
        }

        public async Task<ServiceResult> CancelAsync(int id)
        {
            if (_tenant.UserId == null) return ServiceResult.Forbidden();

            // Atomic: only a Pending request of this user changes state, whatever happens concurrently.
            var affected = await _db.InstitutionRequests
                .Where(r => r.Id == id && r.RequestedByUserId == _tenant.UserId && r.Status == InstitutionRequestStatus.Pending)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Status, InstitutionRequestStatus.Cancelled)
                    .SetProperty(r => r.UpdatedAt, DateTime.UtcNow));

            if (affected == 1) return ServiceResult.Ok();

            var exists = await _db.InstitutionRequests.AnyAsync(r => r.Id == id && r.RequestedByUserId == _tenant.UserId);
            return exists
                ? ServiceResult.Fail(ServiceErrorKind.Conflict, "Only pending requests can be cancelled.")
                : ServiceResult.NotFound();
        }

        public async Task<ServiceResult<InstitutionInput>> GetResubmitInputAsync(int rejectedRequestId)
        {
            if (_tenant.UserId == null) return ServiceResult<InstitutionInput>.Forbidden();
            var request = await _db.InstitutionRequests.AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == rejectedRequestId && r.RequestedByUserId == _tenant.UserId);
            if (request == null) return ServiceResult<InstitutionInput>.NotFound();
            if (request.Status != InstitutionRequestStatus.Rejected)
            {
                return ServiceResult<InstitutionInput>.Fail(ServiceErrorKind.Conflict, "Only rejected requests can be used for a new request.");
            }
            return ServiceResult<InstitutionInput>.Ok(request.ToInput());
        }

        private async Task<ServiceResult?> ValidateCodeAsync(string code, int? excludeRequestId)
        {
            if (await _db.Institutions.AnyAsync(i => i.Code == code))
            {
                return ServiceResult.Fail(ServiceErrorKind.Validation,
                    "An institution with this code is already registered. Contact its administrator or the platform administrator.",
                    nameof(InstitutionInput.Code));
            }

            var duplicatePending = await _db.InstitutionRequests.AnyAsync(r =>
                r.RequestedByUserId == _tenant.UserId && r.Code == code
                && r.Status == InstitutionRequestStatus.Pending
                && (excludeRequestId == null || r.Id != excludeRequestId));
            if (duplicatePending)
            {
                return ServiceResult.Fail(ServiceErrorKind.Validation,
                    "You already have a pending request for this code.", nameof(InstitutionInput.Code));
            }
            return null;
        }

        // ------------------------------------------------------------------ platform administrator

        public async Task<ServiceResult<IReadOnlyList<InstitutionRequestListItem>>> ListAsync(InstitutionRequestStatus? status)
        {
            if (!_tenant.IsPlatformAdmin) return ServiceResult<IReadOnlyList<InstitutionRequestListItem>>.Forbidden();

            var query = _db.InstitutionRequests.AsNoTracking();
            if (status != null) query = query.Where(r => r.Status == status);

            var items = await query
                .OrderBy(r => r.Status == InstitutionRequestStatus.Pending ? 0 : 1)
                .ThenByDescending(r => r.RequestedAt).ThenByDescending(r => r.Id)
                .Select(r => new InstitutionRequestListItem(
                    r.Id, r.Name, r.Code, r.City, r.County, r.RequestedBy!.Username,
                    r.RequestedAt, r.Status, r.ReviewedAt, r.ReviewNotes, r.InstitutionId,
                    r.Status == InstitutionRequestStatus.Pending && _db.Institutions.Any(i => i.Code == r.Code)))
                .ToListAsync();
            return ServiceResult<IReadOnlyList<InstitutionRequestListItem>>.Ok(items);
        }

        public async Task<IReadOnlyDictionary<InstitutionRequestStatus, int>> CountByStatusAsync()
        {
            var counts = Enum.GetValues<InstitutionRequestStatus>().ToDictionary(s => s, _ => 0);
            if (!_tenant.IsPlatformAdmin) return counts;

            var rows = await _db.InstitutionRequests.GroupBy(r => r.Status)
                .Select(g => new { g.Key, Count = g.Count() }).ToListAsync();
            foreach (var row in rows) counts[row.Key] = row.Count;
            return counts;
        }

        public async Task<int> CountPendingAsync() =>
            _tenant.IsPlatformAdmin
                ? await _db.InstitutionRequests.CountAsync(r => r.Status == InstitutionRequestStatus.Pending)
                : 0;

        public async Task<bool> IsCodeRegisteredAsync(string code) =>
            _tenant.IsPlatformAdmin && await _db.Institutions.AnyAsync(i => i.Code == code);

        public async Task<ServiceResult<int>> ApproveAsync(int id, string? notes)
        {
            if (!_tenant.IsPlatformAdmin) return ServiceResult<int>.Forbidden();
            notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
            if (notes?.Length > ReviewNotesMaxLength)
            {
                return ServiceResult<int>.Fail(ServiceErrorKind.Validation, "The notes are too long.", "ReviewNotes");
            }

            var now = DateTime.UtcNow;
            await using var tx = await _db.Database.BeginTransactionAsync();

            // 1. Claim the request. The UPDATE takes an exclusive row lock held until commit, so a
            //    concurrent approval / rejection / cancellation waits and then finds it no longer Pending.
            var claimed = await _db.InstitutionRequests
                .Where(r => r.Id == id && r.Status == InstitutionRequestStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.ReviewedAt, now));
            if (claimed == 0)
            {
                await tx.RollbackAsync();
                return await _db.InstitutionRequests.AnyAsync(r => r.Id == id)
                    ? ServiceResult<int>.Fail(ServiceErrorKind.Conflict, "The request has already been processed.")
                    : ServiceResult<int>.NotFound();
            }

            var request = await _db.InstitutionRequests.AsNoTracking().FirstAsync(r => r.Id == id);

            // 2. The code must still be free. An existing institution with the same code never grants
            //    the requester access to it: the approval stops and the request stays Pending.
            if (await _db.Institutions.AnyAsync(i => i.Code == request.Code))
            {
                await tx.RollbackAsync();
                return ServiceResult<int>.Fail(ServiceErrorKind.Conflict,
                    "An institution with this code already exists. The request was not approved; reject it or ask the requester to correct the code.");
            }

            using (_db.BeginPlatformScope())
            {
                // 3. Create the institution.
                var institution = request.ToInstitution();
                institution.IsActive = true;
                institution.CreatedAt = now;
                institution.CreatedByUserId = _tenant.UserId;
                _db.Institutions.Add(institution);
                try
                {
                    await _db.SaveChangesAsync();
                }
                catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
                {
                    await tx.RollbackAsync();
                    _db.ChangeTracker.Clear();
                    return ServiceResult<int>.Fail(ServiceErrorKind.Conflict,
                        "An institution with this code already exists. The request was not approved; reject it or ask the requester to correct the code.");
                }

                // 4. The requester becomes a member with the role InstitutionAdmin.
                var hasDefault = await _db.UserInstitutions.IgnoreQueryFilters()
                    .AnyAsync(m => m.UserId == request.RequestedByUserId && m.IsDefault);
                var adminRoleId = await _db.InstitutionRoles
                    .Where(r => r.Code == InstitutionRoleCodes.InstitutionAdmin).Select(r => r.Id).SingleAsync();

                var membership = new UserInstitution
                {
                    UserId = request.RequestedByUserId,
                    InstitutionId = institution.Id,
                    IsActive = true,
                    IsDefault = !hasDefault,
                    CreatedAt = now,
                    CreatedByUserId = _tenant.UserId
                };
                membership.Roles.Add(new UserInstitutionRole
                {
                    InstitutionRoleId = adminRoleId,
                    AssignedAt = now,
                    AssignedByUserId = _tenant.UserId
                });
                _db.UserInstitutions.Add(membership);
                await _db.SaveChangesAsync();

                // 5. Close the request.
                await _db.InstitutionRequests
                    .Where(r => r.Id == id)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(r => r.Status, InstitutionRequestStatus.Approved)
                        .SetProperty(r => r.InstitutionId, institution.Id)
                        .SetProperty(r => r.ReviewedByUserId, _tenant.UserId)
                        .SetProperty(r => r.ReviewedAt, now)
                        .SetProperty(r => r.ReviewNotes, notes));

                await tx.CommitAsync();
                return ServiceResult<int>.Ok(institution.Id);
            }
        }

        public async Task<ServiceResult> RejectAsync(int id, string notes)
        {
            if (!_tenant.IsPlatformAdmin) return ServiceResult.Forbidden();
            notes = notes?.Trim() ?? string.Empty;
            if (notes.Length == 0)
            {
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The reason for rejection is required.", "ReviewNotes");
            }
            if (notes.Length > ReviewNotesMaxLength)
            {
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The notes are too long.", "ReviewNotes");
            }

            var now = DateTime.UtcNow;
            var affected = await _db.InstitutionRequests
                .Where(r => r.Id == id && r.Status == InstitutionRequestStatus.Pending)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Status, InstitutionRequestStatus.Rejected)
                    .SetProperty(r => r.ReviewedByUserId, _tenant.UserId)
                    .SetProperty(r => r.ReviewedAt, now)
                    .SetProperty(r => r.ReviewNotes, notes));

            if (affected == 1) return ServiceResult.Ok();
            return await _db.InstitutionRequests.AnyAsync(r => r.Id == id)
                ? ServiceResult.Fail(ServiceErrorKind.Conflict, "The request has already been processed.")
                : ServiceResult.NotFound();
        }
    }
}
