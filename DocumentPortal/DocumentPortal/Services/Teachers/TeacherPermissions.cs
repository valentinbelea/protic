using DocumentPortal.Models.Institutions;
using DocumentPortal.Services.Tenancy;

namespace DocumentPortal.Services.Teachers
{
    /// <summary>
    /// Rights on the teachers of the active institution (roles accumulate).
    ///
    /// | Role                                          | View                         | Teachers, subjects, norms | Account association |
    /// |-----------------------------------------------|------------------------------|---------------------------|---------------------|
    /// | InstitutionAdmin                              | all                          | yes                       | yes                 |
    /// | TimetableManager, Secretariat                 | all                          | yes                       | no                  |
    /// | Director                                      | all                          | no                        | no                  |
    /// | Teacher                                       | professional data + own data | no                        | no                  |
    /// | Viewer                                        | professional data            | no                        | no                  |
    ///
    /// "Professional data": code, names, title, color, subjects and the daily/gap limits. Contact data, internal notes
    /// and contract data (employment type, norm, weekly maximum) are shown only to the roles that see everything
    /// (and to a teacher for their own record). The identity data of a teacher shared by several institutions is
    /// changed only by the platform administrator.
    /// </summary>
    public sealed record TeacherPermissions(bool CanView, bool CanManage, bool CanLinkAccounts, bool CanSeeAll, bool CanEditShared)
    {
        public static TeacherPermissions For(ITenantContext tenant)
        {
            var member = tenant.InstitutionId != null && tenant.Roles.Count > 0;
            var admin = member && tenant.HasRole(InstitutionRoleCodes.InstitutionAdmin);
            var manage = admin || member && (tenant.HasRole(InstitutionRoleCodes.TimetableManager) || tenant.HasRole(InstitutionRoleCodes.Secretariat));
            var seeAll = manage || member && tenant.HasRole(InstitutionRoleCodes.Director);
            return new TeacherPermissions(member, manage, admin, seeAll, tenant.IsPlatformAdmin);
        }

        /// <summary>Contact data, notes and contract data of a record (all of them, or only the user's own record).</summary>
        public bool CanSeePrivate(bool isOwn) => CanSeeAll || isOwn;
    }
}
