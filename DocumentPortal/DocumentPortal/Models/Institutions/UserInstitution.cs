using System;
using System.Collections.Generic;

namespace DocumentPortal.Models.Institutions
{
    /// <summary>Membership of a user in an institution.</summary>
    public class UserInstitution : IInstitutionScoped
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public int InstitutionId { get; set; }
        public bool IsActive { get; set; } = true;
        /// <summary>At most one default membership per user (filtered unique index).</summary>
        public bool IsDefault { get; set; }

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }

        public User? User { get; set; }
        public Institution? Institution { get; set; }
        public ICollection<UserInstitutionRole> Roles { get; set; } = new List<UserInstitutionRole>();
    }
}
