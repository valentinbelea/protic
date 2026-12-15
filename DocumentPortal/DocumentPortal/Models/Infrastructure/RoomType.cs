using System;
using System.Collections.Generic;

namespace DocumentPortal.Models.Infrastructure
{
    /// <summary>
    /// Room type. System types (InstitutionId null, IsSystem) are shared by all institutions and managed by
    /// the platform administrator; institutions may add their own types with codes distinct from the system ones.
    /// Visibility: system types plus the types of the active institution (global query filter).
    /// </summary>
    public class RoomType : DocumentPortal.Models.Institutions.ISharedNomenclature
    {
        public int Id { get; set; }
        public int? InstitutionId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        /// <summary>#RRGGBB, used for badges and later in the timetable views.</summary>
        public string Color { get; set; } = "#E3E6F1";
        public bool IsSystem { get; set; }
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        /// <summary>System room types (seeded with fixed ids).</summary>
        public static readonly IReadOnlyList<RoomType> SystemTypes = new[]
        {
            Sys(1, "GENERAL", "Sală de clasă", "#DCE8FB"),
            Sys(2, "INFO", "Laborator informatică", "#D6F0EE"),
            Sys(3, "CHIM", "Laborator chimie", "#F6DCEB"),
            Sys(4, "FIZ", "Laborator fizică", "#E4DDF7"),
            Sys(5, "BIO", "Laborator biologie", "#DDF1D9"),
            Sys(6, "SPORT", "Sală de sport", "#FFE2C7"),
            Sys(7, "TEREN", "Teren de sport", "#E8F3C9"),
            Sys(8, "MULTI", "Sală multifuncțională", "#FFF1B8"),
            Sys(9, "ATELIER", "Atelier", "#EBDCCB"),
            Sys(10, "AMF", "Amfiteatru", "#F8D7D3")
        };

        private static RoomType Sys(int id, string code, string name, string color) => new()
        {
            Id = id, Code = code, Name = name, Color = color, IsSystem = true, IsActive = true,
            CreatedAt = new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc)
        };
    }
}
