using System;
using System.Collections.Generic;
using DocumentPortal.Models.Institutions;

namespace DocumentPortal.Models.Subjects
{
    /// <summary>Indicator of how demanding a subject is (used later to spread demanding subjects over the day/week).</summary>
    public enum DifficultyLevel : byte
    {
        Low = 1,
        Medium = 2,
        High = 3
    }

    /// <summary>Compatibility of a subject (or one of its activities) with a room type.</summary>
    public enum RoomRequirementLevel : byte
    {
        /// <summary>Only the mandatory room types are eligible (as alternatives).</summary>
        Mandatory = 1,
        /// <summary>Eligible and tried first.</summary>
        Preferred = 2,
        /// <summary>Eligible, without priority.</summary>
        Allowed = 3
    }

    /// <summary>Subject of an institution. Independent of the school year.</summary>
    public class Subject : IInstitutionScoped
    {
        public int Id { get; set; }
        public int InstitutionId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>Short form for the compact timetable views.</summary>
        public string Abbreviation { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DifficultyLevel DifficultyLevel { get; set; } = DifficultyLevel.Medium;
        public string Color { get; set; } = "#DCE8FB";
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; } = true;
        /// <summary>Standard subject this one is associated with (confirmed mapping, reused by the takeovers of templates).</summary>
        public int? StandardItemId { get; set; }

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public List<SubjectActivityType> ActivityTypes { get; set; } = new();
        public List<SubjectRoomRequirement> RoomRequirements { get; set; } = new();
    }

    /// <summary>
    /// Activity type (theory, laboratory…). Like room types: system types (InstitutionId null) shared by all
    /// institutions and read only for them, plus own types of each institution.
    /// </summary>
    public class ActivityType : ISharedNomenclature
    {
        public int Id { get; set; }
        public int? InstitutionId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Abbreviation { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsSystem { get; set; }
        public bool IsActive { get; set; } = true;
        public int DisplayOrder { get; set; }

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public const string Theory = "THEORY";

        /// <summary>System activity types (seeded with fixed ids).</summary>
        public static readonly IReadOnlyList<ActivityType> SystemTypes = new[]
        {
            Sys(1, Theory, "Teorie", "T", 10),
            Sys(2, "LAB", "Laborator", "Lab", 20),
            Sys(3, "PRACTICE", "Practică", "Pr", 30),
            Sys(4, "SEMINAR", "Seminar", "Sem", 40),
            Sys(5, "WORKSHOP", "Atelier", "At", 50),
            Sys(6, "PROJECT", "Proiect", "Proi", 60)
        };

        private static ActivityType Sys(int id, string code, string name, string abbreviation, int order) => new()
        {
            Id = id, Code = code, Name = name, Abbreviation = abbreviation, DisplayOrder = order,
            IsSystem = true, IsActive = true, CreatedAt = new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc)
        };
    }

    /// <summary>Activity types a subject is taught with (many to many).</summary>
    public class SubjectActivityType : IInstitutionScoped
    {
        public int InstitutionId { get; set; }
        public int SubjectId { get; set; }
        public int ActivityTypeId { get; set; }

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }

        public Subject? Subject { get; set; }
        public ActivityType? ActivityType { get; set; }
    }

    /// <summary>
    /// Room type rule of a subject. ActivityTypeId null = general rule of the subject; rules of an activity type
    /// replace the general rules entirely for that activity. A rule set (subject + activity or general) either has
    /// only mandatory rules, or only preferred / allowed rules.
    /// </summary>
    public class SubjectRoomRequirement : IInstitutionScoped
    {
        public int Id { get; set; }
        public int InstitutionId { get; set; }
        public int SubjectId { get; set; }
        public int? ActivityTypeId { get; set; }
        public int RoomTypeId { get; set; }
        public RoomRequirementLevel Level { get; set; }
        /// <summary>The capacity of the room is its number of equipped seats (rooms without confirmed equipped seats are not eligible).</summary>
        public bool RequiresEquippedSeat { get; set; }

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }

        public Subject? Subject { get; set; }
        public Infrastructure.RoomType? RoomType { get; set; }
    }
}
