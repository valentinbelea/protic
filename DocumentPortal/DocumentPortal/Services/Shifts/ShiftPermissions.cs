using DocumentPortal.Models.Institutions;
using DocumentPortal.Services.Tenancy;

namespace DocumentPortal.Services.Shifts
{
    /// <summary>
    /// Rights on shifts, time slots and the default shift of the levels in the active institution (roles accumulate).
    ///
    /// | Role                                        | View | Manage |
    /// |---------------------------------------------|------|--------|
    /// | InstitutionAdmin, TimetableManager          | yes  | yes    |
    /// | Director, Secretariat, Teacher, Viewer      | yes  | no     |
    ///
    /// A closed school year is read only for everybody.
    /// </summary>
    public sealed record ShiftPermissions(bool CanView, bool CanManage)
    {
        public static ShiftPermissions For(ITenantContext tenant)
        {
            var member = tenant.InstitutionId != null && tenant.Roles.Count > 0;
            var manage = member && (tenant.HasRole(InstitutionRoleCodes.InstitutionAdmin) || tenant.HasRole(InstitutionRoleCodes.TimetableManager));
            return new ShiftPermissions(member, manage);
        }
    }
}
