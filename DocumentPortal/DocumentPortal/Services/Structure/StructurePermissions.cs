using DocumentPortal.Models.Institutions;
using DocumentPortal.Services.Tenancy;

namespace DocumentPortal.Services.Structure
{
    /// <summary>
    /// Rights on the education structure of the active institution (roles accumulate).
    ///
    /// | Role                                          | View | Manage |
    /// |-----------------------------------------------|------|--------|
    /// | InstitutionAdmin, TimetableManager            | yes  | yes    |
    /// | Director, Secretariat, Teacher, Viewer        | yes  | no     |
    /// </summary>
    public sealed record StructurePermissions(bool CanView, bool CanManage)
    {
        public static StructurePermissions For(ITenantContext tenant)
        {
            var member = tenant.InstitutionId != null && tenant.Roles.Count > 0;
            var manage = member && (tenant.HasRole(InstitutionRoleCodes.InstitutionAdmin) || tenant.HasRole(InstitutionRoleCodes.TimetableManager));
            return new StructurePermissions(member, manage);
        }
    }
}
