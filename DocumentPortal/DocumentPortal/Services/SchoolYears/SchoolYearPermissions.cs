using DocumentPortal.Models.Institutions;
using DocumentPortal.Services.Tenancy;

namespace DocumentPortal.Services.SchoolYears
{
    /// <summary>
    /// Rights on school years and the school calendar in the active institution. Roles accumulate:
    /// a user with several roles gets the union of their rights.
    ///
    /// | Role             | View | Manage years and calendar (incl. current year) | Activate | Close / reopen |
    /// |------------------|------|------------------------------------------------|----------|----------------|
    /// | InstitutionAdmin | yes  | yes                                            | yes      | yes            |
    /// | TimetableManager | yes  | yes                                            | yes      | no             |
    /// | Director         | yes  | no                                             | yes      | yes            |
    /// | Secretariat, Teacher, Viewer | yes | no                                 | no       | no             |
    /// </summary>
    public sealed record SchoolYearPermissions(bool CanView, bool CanManage, bool CanActivate, bool CanCloseOrReopen)
    {
        public static readonly SchoolYearPermissions None = new(false, false, false, false);

        public static SchoolYearPermissions For(ITenantContext tenant)
        {
            if (tenant.InstitutionId == null || tenant.Roles.Count == 0) return None;
            var admin = tenant.HasRole(InstitutionRoleCodes.InstitutionAdmin);
            var manager = tenant.HasRole(InstitutionRoleCodes.TimetableManager);
            var director = tenant.HasRole(InstitutionRoleCodes.Director);
            return new SchoolYearPermissions(
                CanView: true,
                CanManage: admin || manager,
                CanActivate: admin || manager || director,
                CanCloseOrReopen: admin || director);
        }
    }
}
