using System;

namespace DocumentPortal.Models.Institutions
{
    /// <summary>A role held by a member inside the institution of the membership.</summary>
    public class UserInstitutionRole
    {
        public int UserInstitutionId { get; set; }
        public int InstitutionRoleId { get; set; }
        public DateTime AssignedAt { get; set; }
        public int? AssignedByUserId { get; set; }

        public UserInstitution? UserInstitution { get; set; }
        public InstitutionRole? InstitutionRole { get; set; }
    }
}
