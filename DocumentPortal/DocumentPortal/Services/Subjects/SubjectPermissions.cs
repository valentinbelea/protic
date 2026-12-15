using DocumentPortal.Models.Institutions;
using DocumentPortal.Services.Tenancy;

namespace DocumentPortal.Services.Subjects
{
    /// <summary>
    /// Rights on subjects, activity types and room compatibility in the active institution (roles accumulate).
    ///
    /// | Role                               | View | Subjects, own activity types | Room compatibility |
    /// |------------------------------------|------|------------------------------|--------------------|
    /// | InstitutionAdmin, TimetableManager | yes  | yes                          | yes                |
    /// | Secretariat                        | yes  | yes                          | no                 |
    /// | Director, Teacher, Viewer          | yes  | no                           | no                 |
    ///
    /// System activity types are managed only by the platform administrator (global role Admin).
    /// </summary>
    public sealed record SubjectPermissions(bool CanView, bool CanManageSubjects, bool CanManageCompatibility, bool CanManageSystemTypes)
    {
        public static SubjectPermissions For(ITenantContext tenant)
        {
            var member = tenant.InstitutionId != null && tenant.Roles.Count > 0;
            var full = member && (tenant.HasRole(InstitutionRoleCodes.InstitutionAdmin) || tenant.HasRole(InstitutionRoleCodes.TimetableManager));
            var secretariat = member && tenant.HasRole(InstitutionRoleCodes.Secretariat);
            return new SubjectPermissions(member, full || secretariat, full, tenant.IsPlatformAdmin);
        }
    }
}
