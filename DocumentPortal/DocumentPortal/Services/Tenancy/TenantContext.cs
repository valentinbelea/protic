using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using DocumentPortal.Data;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Tenancy
{
    public class TenantContext : ITenantContext
    {
        private readonly ApplicationDbContext _db;
        private readonly TenantState _state;
        private static readonly IReadOnlyCollection<string> NoRoles = Array.Empty<string>();

        public TenantContext(ApplicationDbContext db, TenantState state)
        {
            _db = db;
            _state = state;
        }

        public bool IsInitialized { get; private set; }
        public bool IsAuthenticated { get; private set; }
        public int? UserId { get; private set; }
        public string? UserName { get; private set; }
        public bool IsPlatformAdmin { get; private set; }
        public int? InstitutionId => ActiveMembership?.InstitutionId;
        public TenantMembership? ActiveMembership { get; private set; }
        public IReadOnlyList<TenantMembership> Memberships { get; private set; } = Array.Empty<TenantMembership>();
        public bool RequiresSelection { get; private set; }
        public IReadOnlyCollection<string> Roles => ActiveMembership?.Roles ?? NoRoles;

        public bool HasRole(string roleCode) => Roles.Contains(roleCode, StringComparer.Ordinal);
        public bool HasAnyRole(params string[] roleCodes) => roleCodes.Any(HasRole);

        public async Task InitializeAsync(ClaimsPrincipal principal)
        {
            IsInitialized = true;
            IsAuthenticated = principal.Identity?.IsAuthenticated == true;
            ActiveMembership = null;
            Memberships = Array.Empty<TenantMembership>();
            RequiresSelection = false;
            _state.InstitutionId = null;

            if (!IsAuthenticated) return;

            UserName = principal.Identity!.Name;
            IsPlatformAdmin = principal.IsInRole("Admin");
            UserId = await ResolveUserIdAsync(principal);
            if (UserId == null) return;

            Memberships = await TenantMembershipLoader.LoadAsync(_db, UserId.Value);

            int? requested = int.TryParse(principal.FindFirstValue(TenantClaimTypes.ActiveInstitutionId), out var claimed)
                ? claimed
                : null;

            ActiveMembership = TenantSelection.Choose(Memberships, requested);
            RequiresSelection = ActiveMembership == null && Memberships.Count > 1;
            _state.InstitutionId = ActiveMembership?.InstitutionId;
        }

        private async Task<int?> ResolveUserIdAsync(ClaimsPrincipal principal)
        {
            if (int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            {
                // The account may have been deleted since the cookie was issued.
                return await _db.Users.AnyAsync(u => u.Id == id) ? id : null;
            }

            // Cookies issued before this version only carry the user name.
            var name = principal.Identity?.Name;
            if (string.IsNullOrEmpty(name)) return null;
            return await _db.Users.Where(u => u.Username == name).Select(u => (int?)u.Id).FirstOrDefaultAsync();
        }
    }

    /// <summary>Loads the active memberships (in active institutions) of a user, across institutions.</summary>
    public static class TenantMembershipLoader
    {
        public static async Task<IReadOnlyList<TenantMembership>> LoadAsync(ApplicationDbContext db, int userId)
        {
            var rows = await db.UserInstitutions
                .IgnoreQueryFilters() // the user's own memberships in every institution
                .AsNoTracking()
                .Where(m => m.UserId == userId && m.IsActive && m.Institution!.IsActive)
                .OrderBy(m => m.Institution!.Name)
                .Select(m => new
                {
                    m.Id,
                    m.InstitutionId,
                    m.Institution!.Name,
                    m.Institution.ShortName,
                    m.Institution.Code,
                    m.IsDefault,
                    Roles = m.Roles.Select(r => r.InstitutionRole!.Code).ToList()
                })
                .ToListAsync();

            return rows
                .Select(r => new TenantMembership(r.Id, r.InstitutionId, r.Name, r.ShortName, r.Code, r.IsDefault, r.Roles))
                .ToList();
        }
    }

    public static class TenantSelection
    {
        /// <summary>
        /// Requested institution if the user is still an active member; otherwise the default one;
        /// otherwise the only one; otherwise none (the user must choose).
        /// </summary>
        public static TenantMembership? Choose(IReadOnlyList<TenantMembership> memberships, int? requestedInstitutionId)
        {
            if (requestedInstitutionId != null)
            {
                var requested = memberships.FirstOrDefault(m => m.InstitutionId == requestedInstitutionId);
                if (requested != null) return requested;
            }

            return memberships.FirstOrDefault(m => m.IsDefault)
                   ?? (memberships.Count == 1 ? memberships[0] : null);
        }
    }
}
