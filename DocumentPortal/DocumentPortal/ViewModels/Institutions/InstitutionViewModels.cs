using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Services.Institutions;

namespace DocumentPortal.ViewModels.Institutions
{
    /// <summary>Create / edit institution dialog (platform administrator and institution administrator).</summary>
    public class InstitutionFormModel
    {
        public int? Id { get; set; }
        public InstitutionInput Input { get; set; } = new();
        /// <summary>Institution administrators cannot change the code.</summary>
        public bool CodeReadOnly { get; set; }
        /// <summary>Controller that receives the post.</summary>
        public string FormController { get; set; } = "Institutions";
    }

    /// <summary>Registration request dialog (requesting user).</summary>
    public class InstitutionRequestFormModel
    {
        public int? Id { get; set; }
        public string? RowVersion { get; set; }
        public int? PreviousRequestId { get; set; }
        public string? PreviousReviewNotes { get; set; }
        public InstitutionInput Input { get; set; } = new();
    }

    /// <summary>Approve / reject dialog (platform administrator).</summary>
    public class InstitutionRequestReviewModel
    {
        public int Id { get; set; }
        public InstitutionRequest? Request { get; set; }
        public bool CodeAlreadyRegistered { get; set; }

        [Display(Name = "Review notes")]
        [StringLength(1000, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? ReviewNotes { get; set; }
    }

    public class InstitutionRequestsIndexModel
    {
        public InstitutionRequestStatus? Status { get; set; }
        public IReadOnlyList<InstitutionRequestListItem> Items { get; set; } = new List<InstitutionRequestListItem>();
        public IReadOnlyDictionary<InstitutionRequestStatus, int> Counts { get; set; } = new Dictionary<InstitutionRequestStatus, int>();
    }

    public class InstitutionsIndexModel
    {
        public string? Search { get; set; }
        public bool? IsActive { get; set; }
        public IReadOnlyList<InstitutionListItem> Items { get; set; } = new List<InstitutionListItem>();
        public int PendingRequests { get; set; }
    }

    public class InstitutionMembersModel
    {
        public Institution Institution { get; set; } = new();
        /// <summary>Set when a platform administrator manages an institution (query string id).</summary>
        public int? RouteInstitutionId { get; set; }
        public IReadOnlyList<InstitutionMemberItem> Members { get; set; } = new List<InstitutionMemberItem>();
        public IReadOnlyList<InstitutionRole> Roles { get; set; } = new List<InstitutionRole>();
    }

    public class AddMemberModel
    {
        public int? InstitutionId { get; set; }

        [Display(Name = "Username")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(256, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Username { get; set; } = string.Empty;

        public List<string> Roles { get; set; } = new();
        public IReadOnlyList<InstitutionRole> AvailableRoles { get; set; } = new List<InstitutionRole>();
    }

    public class MemberRolesModel
    {
        public int? InstitutionId { get; set; }
        public int MembershipId { get; set; }
        public string Username { get; set; } = string.Empty;
        public List<string> Roles { get; set; } = new();
        public IReadOnlyList<InstitutionRole> AvailableRoles { get; set; } = new List<InstitutionRole>();
    }
}
