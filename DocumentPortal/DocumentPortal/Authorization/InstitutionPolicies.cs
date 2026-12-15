using DocumentPortal.Models.Institutions;
using Microsoft.AspNetCore.Authorization;

namespace DocumentPortal.Authorization
{
    public static class InstitutionPolicies
    {
        /// <summary>Global role "Admin" (platform administrator).</summary>
        public const string PlatformAdmin = "PlatformAdmin";
        /// <summary>Any active role in the active institution.</summary>
        public const string InstitutionMember = "InstitutionMember";
        /// <summary>Role InstitutionAdmin in the active institution.</summary>
        public const string InstitutionAdmin = "InstitutionAdmin";

        public static void Register(AuthorizationOptions options)
        {
            options.AddPolicy(PlatformAdmin, p => p.RequireAuthenticatedUser().RequireRole("Admin"));
            options.AddPolicy(InstitutionMember, p => p.RequireAuthenticatedUser()
                .AddRequirements(new InstitutionRoleRequirement(InstitutionRoleCodes.All.ToArray())));
            options.AddPolicy(InstitutionAdmin, p => p.RequireAuthenticatedUser()
                .AddRequirements(new InstitutionRoleRequirement(InstitutionRoleCodes.InstitutionAdmin)));
        }
    }
}
