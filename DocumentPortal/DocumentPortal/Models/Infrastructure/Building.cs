using System;
using DocumentPortal.Models.Institutions;

namespace DocumentPortal.Models.Infrastructure
{
    /// <summary>Building (school body) of an institution. Optional: rooms may have no building.</summary>
    public class Building : IInstitutionScoped
    {
        public int Id { get; set; }
        public int InstitutionId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Address { get; set; }
        public bool IsActive { get; set; } = true;
        public string? Notes { get; set; }

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    }

    /// <summary>
    /// Travel time between two buildings of the same institution. Times are symmetric: one row per
    /// pair, stored with BuildingAId &lt; BuildingBId. No row means "unknown" (not zero).
    /// </summary>
    public class BuildingDistance : IInstitutionScoped
    {
        public int InstitutionId { get; set; }
        public int BuildingAId { get; set; }
        public int BuildingBId { get; set; }
        public short TravelMinutes { get; set; }

        public DateTime UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }

        public Building? BuildingA { get; set; }
        public Building? BuildingB { get; set; }
    }
}
