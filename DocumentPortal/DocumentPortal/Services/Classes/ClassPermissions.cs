using DocumentPortal.Models.Institutions;
using DocumentPortal.Services.Tenancy;

namespace DocumentPortal.Services.Classes
{
    /// <summary>
    /// Rights on the classes, the groups of students and the home rooms of the active institution (roles accumulate).
    ///
    /// | Role                                                  | View | Manage |
    /// |-------------------------------------------------------|------|--------|
    /// | InstitutionAdmin, TimetableManager, Secretariat       | yes  | yes    |
    /// | Director, Teacher, Viewer                             | yes  | no     |
    ///
    /// A closed school year is read only for everybody.
    /// </summary>
    public sealed record ClassPermissions(bool CanView, bool CanManage)
    {
        public static ClassPermissions For(ITenantContext tenant)
        {
            var member = tenant.InstitutionId != null && tenant.Roles.Count > 0;
            var manage = member && (tenant.HasRole(InstitutionRoleCodes.InstitutionAdmin)
                                    || tenant.HasRole(InstitutionRoleCodes.TimetableManager)
                                    || tenant.HasRole(InstitutionRoleCodes.Secretariat));
            return new ClassPermissions(member, manage);
        }
    }
}
