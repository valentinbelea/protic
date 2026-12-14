using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;

namespace DocumentPortal.Services.Tenancy
{
    /// <summary>
    /// Request-scoped view of the current user and the active institution. Memberships and roles are
    /// read from the database on every request, so revoking a membership or a role takes effect
    /// immediately, without waiting for the authentication cookie to expire.
    /// </summary>
    public interface ITenantContext
    {
        bool IsInitialized { get; }
        bool IsAuthenticated { get; }
        int? UserId { get; }
        string? UserName { get; }

        /// <summary>Global role "Admin" (platform administrator). Institution roles never grant it.</summary>
        bool IsPlatformAdmin { get; }

        /// <summary>Active institution, validated against the user's active memberships; null if none.</summary>
        int? InstitutionId { get; }
        TenantMembership? ActiveMembership { get; }

        /// <summary>Active memberships in active institutions.</summary>
        IReadOnlyList<TenantMembership> Memberships { get; }

        /// <summary>The user belongs to several institutions, has no default and has not chosen one yet.</summary>
        bool RequiresSelection { get; }

        IReadOnlyCollection<string> Roles { get; }
        bool HasRole(string roleCode);
        bool HasAnyRole(params string[] roleCodes);

        Task InitializeAsync(ClaimsPrincipal principal);
    }

    public sealed record TenantMembership(
        int UserInstitutionId,
        int InstitutionId,
        string InstitutionName,
        string? InstitutionShortName,
        string InstitutionCode,
        bool IsDefault,
        IReadOnlyCollection<string> Roles)
    {
        public string DisplayName => string.IsNullOrWhiteSpace(InstitutionShortName) ? InstitutionName : InstitutionShortName!;
    }
}
