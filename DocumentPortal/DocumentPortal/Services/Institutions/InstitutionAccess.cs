using DocumentPortal.Models.Institutions;
using DocumentPortal.Services.Tenancy;

namespace DocumentPortal.Services.Institutions
{
    /// <summary>Server-side rights checks shared by the institution services.</summary>
    internal static class InstitutionAccess
    {
        /// <summary>
        /// Platform administrator, or institution administrator of that institution while it is the
        /// active one. The institution id coming from a request is only trusted after this check.
        /// </summary>
        public static bool CanManage(ITenantContext tenant, int institutionId) =>
            tenant.IsPlatformAdmin
            || (tenant.InstitutionId == institutionId && tenant.HasRole(InstitutionRoleCodes.InstitutionAdmin));

        /// <summary>True when the institution is the active one (queries go through the tenant filter).</summary>
        public static bool IsActiveInstitution(ITenantContext tenant, int institutionId) =>
            tenant.InstitutionId == institutionId;
    }
}
