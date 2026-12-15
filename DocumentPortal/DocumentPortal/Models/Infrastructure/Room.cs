using System;
using DocumentPortal.Models.Institutions;

namespace DocumentPortal.Models.Infrastructure
{
    /// <summary>Room of an institution. Rooms persist across school years (no SchoolYearId).</summary>
    public class Room : IInstitutionScoped
    {
        public int Id { get; set; }
        public int InstitutionId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int RoomTypeId { get; set; }
        /// <summary>Maximum number of students.</summary>
        public short Capacity { get; set; }
        /// <summary>Equipped seats (e.g. computers), at most the capacity; null when not relevant.</summary>
        public short? EquippedSeats { get; set; }
        public int? BuildingId { get; set; }
        /// <summary>0 = ground floor, negative = basement.</summary>
        public short? Floor { get; set; }
        public byte MaxConcurrentActivities { get; set; } = 1;
        public bool IsActive { get; set; } = true;
        public string? Notes { get; set; }

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public RoomType? RoomType { get; set; }
        public Building? Building { get; set; }
    }
}
