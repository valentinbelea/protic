using DocumentPortal.Models.Institutions;
using DocumentPortal.Services.Tenancy;

namespace DocumentPortal.Services.Infrastructure
{
    /// <summary>
    /// Rights on buildings, room types and rooms in the active institution (roles accumulate).
    ///
    /// | Role                               | View | Rooms, buildings, travel times | Own room types |
    /// |------------------------------------|------|--------------------------------|----------------|
    /// | InstitutionAdmin, TimetableManager | yes  | yes                            | yes            |
    /// | Secretariat                        | yes  | yes                            | no             |
    /// | Director, Teacher, Viewer          | yes  | no                             | no             |
    ///
    /// System room types are managed only by the platform administrator (global role Admin).
    /// </summary>
    public sealed record InfrastructurePermissions(bool CanView, bool CanManageRooms, bool CanManageRoomTypes, bool CanManageSystemTypes)
    {
        public static InfrastructurePermissions For(ITenantContext tenant)
        {
            var member = tenant.InstitutionId != null && tenant.Roles.Count > 0;
            var admin = member && tenant.HasRole(InstitutionRoleCodes.InstitutionAdmin);
            var manager = member && tenant.HasRole(InstitutionRoleCodes.TimetableManager);
            var secretariat = member && tenant.HasRole(InstitutionRoleCodes.Secretariat);
            return new InfrastructurePermissions(
                CanView: member,
                CanManageRooms: admin || manager || secretariat,
                CanManageRoomTypes: admin || manager,
                CanManageSystemTypes: tenant.IsPlatformAdmin);
        }
    }
}
