using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Services.Tenancy;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Institutions
{
    /// <summary>Active and default institution of the signed-in user.</summary>
    public interface IInstitutionSessionService
    {
        /// <summary>Makes the institution active for the current user (re-issues the authentication cookie).</summary>
        Task<ServiceResult> SwitchAsync(int institutionId);

        /// <summary>Sets the user's default institution (the one selected automatically after login).</summary>
        Task<ServiceResult> SetDefaultAsync(int institutionId);
    }

    public class InstitutionSessionService : IInstitutionSessionService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;
        private readonly IHttpContextAccessor _http;

        public InstitutionSessionService(ApplicationDbContext db, ITenantContext tenant, IHttpContextAccessor http)
        {
            _db = db;
            _tenant = tenant;
            _http = http;
        }

        public async Task<ServiceResult> SwitchAsync(int institutionId)
        {
            var context = _http.HttpContext;
            if (context == null || _tenant.UserId == null) return ServiceResult.Forbidden();

            // Membership checked against the database, not against the posted id.
            if (_tenant.Memberships.All(m => m.InstitutionId != institutionId))
            {
                return ServiceResult.Fail(ServiceErrorKind.Forbidden, "You are not an active member of this institution.");
            }

            var principal = BuildPrincipal(context.User, _tenant.UserId.Value, institutionId);
            await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal,
                new AuthenticationProperties { IsPersistent = true });
            return ServiceResult.Ok();
        }

        public async Task<ServiceResult> SetDefaultAsync(int institutionId)
        {
            if (_tenant.UserId == null) return ServiceResult.Forbidden();
            if (_tenant.Memberships.All(m => m.InstitutionId != institutionId))
            {
                return ServiceResult.Fail(ServiceErrorKind.Forbidden, "You are not an active member of this institution.");
            }

            var userId = _tenant.UserId.Value;
            await using var tx = await _db.Database.BeginTransactionAsync();
            // Two statements in this order so the filtered unique index (one default per user) always holds.
            await _db.UserInstitutions.IgnoreQueryFilters()
                .Where(m => m.UserId == userId && m.IsDefault && m.InstitutionId != institutionId)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.IsDefault, false));
            await _db.UserInstitutions.IgnoreQueryFilters()
                .Where(m => m.UserId == userId && m.InstitutionId == institutionId && m.IsActive)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.IsDefault, true));
            await tx.CommitAsync();
            return ServiceResult.Ok();
        }

        /// <summary>Copy of the current identity with the user id and the new active institution.</summary>
        public static ClaimsPrincipal BuildPrincipal(ClaimsPrincipal current, int userId, int? institutionId)
        {
            var claims = current.Claims
                .Where(c => c.Type != TenantClaimTypes.ActiveInstitutionId && c.Type != ClaimTypes.NameIdentifier)
                .Select(c => new Claim(c.Type, c.Value))
                .ToList();
            claims.Add(new Claim(ClaimTypes.NameIdentifier, userId.ToString()));
            if (institutionId != null)
            {
                claims.Add(new Claim(TenantClaimTypes.ActiveInstitutionId, institutionId.Value.ToString()));
            }
            return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        }
    }
}
