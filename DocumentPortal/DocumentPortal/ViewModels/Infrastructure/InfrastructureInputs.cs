using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using DocumentPortal.Data.Configurations.Infrastructure;

namespace DocumentPortal.ViewModels.Infrastructure
{
    internal static class Text
    {
        public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    public class BuildingInput
    {
        [Display(Name = "Code")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(InfrastructureLimits.BuildingCode, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Code { get; set; } = string.Empty;

        [Display(Name = "Name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(InfrastructureLimits.BuildingName, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Name { get; set; } = string.Empty;

        [Display(Name = "Address")]
        [StringLength(InfrastructureLimits.Address, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? Address { get; set; }

        [Display(Name = "Notes")]
        [StringLength(InfrastructureLimits.Notes, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? Notes { get; set; }

        public void Normalize()
        {
            Code = (Code ?? string.Empty).Trim().ToUpperInvariant();
            Name = (Name ?? string.Empty).Trim();
            Address = Text.Clean(Address);
            Notes = Text.Clean(Notes);
        }
    }

    public class RoomTypeInput
    {
        [Display(Name = "Code")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(InfrastructureLimits.RoomTypeCode, ErrorMessage = "The {0} field must have at most {1} characters.")]
        [RegularExpression("^[A-Za-z0-9_-]+$", ErrorMessage = "The code may contain only letters, digits, '-' and '_'.")]
        public string Code { get; set; } = string.Empty;

        [Display(Name = "Name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(InfrastructureLimits.RoomTypeName, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Name { get; set; } = string.Empty;

        [Display(Name = "Description")]
        [StringLength(InfrastructureLimits.RoomTypeDescription, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? Description { get; set; }

        [Display(Name = "Color")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [RegularExpression("^#[0-9A-Fa-f]{6}$", ErrorMessage = "The color must be a hex code such as #DCE8FB.")]
        public string Color { get; set; } = "#DCE8FB";

        public void Normalize()
        {
            Code = (Code ?? string.Empty).Trim().ToUpperInvariant();
            Name = (Name ?? string.Empty).Trim();
            Description = Text.Clean(Description);
            Color = (Color ?? string.Empty).Trim().ToUpperInvariant();
        }
    }

    public class RoomInput
    {
        [Display(Name = "Code")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(InfrastructureLimits.RoomCode, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Code { get; set; } = string.Empty;

        [Display(Name = "Name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(InfrastructureLimits.RoomName, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Name { get; set; } = string.Empty;

        [Display(Name = "Room type")]
        [Required(ErrorMessage = "The {0} field is required.")]
        public int? RoomTypeId { get; set; }

        [Display(Name = "Capacity")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [Range(1, InfrastructureLimits.MaxCapacity, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? Capacity { get; set; }

        [Display(Name = "Equipped seats")]
        [Range(0, InfrastructureLimits.MaxCapacity, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? EquippedSeats { get; set; }

        [Display(Name = "Building")]
        public int? BuildingId { get; set; }

        [Display(Name = "Floor")]
        [Range(InfrastructureLimits.MinFloor, InfrastructureLimits.MaxFloor, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? Floor { get; set; }

        [Display(Name = "Concurrent activities")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [Range(1, InfrastructureLimits.MaxConcurrent, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? MaxConcurrentActivities { get; set; } = 1;

        [Display(Name = "Notes")]
        [StringLength(InfrastructureLimits.Notes, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? Notes { get; set; }

        public void Normalize()
        {
            Code = (Code ?? string.Empty).Trim().ToUpperInvariant();
            Name = (Name ?? string.Empty).Trim();
            Notes = Text.Clean(Notes);
        }
    }

    /// <summary>Bulk creation: codes Prefix + number padded to Digits, names NamePrefix + " " + number.</summary>
    public class RoomGenerationInput
    {
        public const int MaxRooms = 200;

        [Display(Name = "Code prefix")]
        [StringLength(10, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? CodePrefix { get; set; }

        [Display(Name = "From number")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [Range(0, 99999, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? From { get; set; } = 1;

        [Display(Name = "To number")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [Range(0, 99999, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? To { get; set; } = 10;

        [Display(Name = "Minimum digits")]
        [Range(1, 6, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int Digits { get; set; } = 3;

        [Display(Name = "Name prefix")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(80, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string NamePrefix { get; set; } = string.Empty;

        [Display(Name = "Room type")]
        [Required(ErrorMessage = "The {0} field is required.")]
        public int? RoomTypeId { get; set; }

        [Display(Name = "Building")]
        public int? BuildingId { get; set; }

        [Display(Name = "Floor")]
        [Range(InfrastructureLimits.MinFloor, InfrastructureLimits.MaxFloor, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? Floor { get; set; }

        [Display(Name = "Capacity")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [Range(1, InfrastructureLimits.MaxCapacity, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? Capacity { get; set; } = 30;

        [Display(Name = "Equipped seats")]
        [Range(0, InfrastructureLimits.MaxCapacity, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? EquippedSeats { get; set; }

        [Display(Name = "Concurrent activities")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [Range(1, InfrastructureLimits.MaxConcurrent, ErrorMessage = "The {0} field must be between {1} and {2}.")]
        public int? MaxConcurrentActivities { get; set; } = 1;

        /// <summary>Codes checked in the preview (the ones to create).</summary>
        public List<string> Selected { get; set; } = new();

        public void Normalize()
        {
            CodePrefix = (CodePrefix ?? string.Empty).Trim().ToUpperInvariant();
            NamePrefix = (NamePrefix ?? string.Empty).Trim();
            Selected ??= new List<string>();
        }
    }

    /// <summary>What happens to the active rooms of a building or room type being deactivated.</summary>
    public enum DependentRoomsAction
    {
        /// <summary>Refuse while active rooms depend on it.</summary>
        None = 0,
        /// <summary>Deactivate the dependent rooms too.</summary>
        DeactivateRooms = 1,
        /// <summary>Move the rooms to another building / type (for buildings: no target = no building).</summary>
        MoveRooms = 2
    }

    public class RoomFilter
    {
        public string? Search { get; set; }
        /// <summary>Building id; 0 = rooms without a building.</summary>
        public int? BuildingId { get; set; }
        public int? Floor { get; set; }
        public int? RoomTypeId { get; set; }
        public int? MinCapacity { get; set; }
        /// <summary>"active", "inactive" or empty (all).</summary>
        public string? Status { get; set; }
    }
}
