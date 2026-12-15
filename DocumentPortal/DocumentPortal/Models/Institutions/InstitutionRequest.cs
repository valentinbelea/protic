using System;

namespace DocumentPortal.Models.Institutions
{
    /// <summary>
    /// A user's request to register an institution. Holds a copy of the institution data
    /// until a platform administrator approves (creates the institution) or rejects it.
    /// </summary>
    public class InstitutionRequest
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
        public string? ShortName { get; set; }
        public string Code { get; set; } = string.Empty;
        public string? FiscalCode { get; set; }
        public string Address { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string County { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string? Website { get; set; }

        public int RequestedByUserId { get; set; }
        public DateTime RequestedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public InstitutionRequestStatus Status { get; set; } = InstitutionRequestStatus.Pending;

        public int? ReviewedByUserId { get; set; }
        public DateTime? ReviewedAt { get; set; }
        public string? ReviewNotes { get; set; }

        /// <summary>Set when the request is approved.</summary>
        public int? InstitutionId { get; set; }

        /// <summary>The rejected request this one was created from, if any.</summary>
        public int? PreviousRequestId { get; set; }

        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public User? RequestedBy { get; set; }
        public Institution? Institution { get; set; }
        public InstitutionRequest? PreviousRequest { get; set; }
    }
}
