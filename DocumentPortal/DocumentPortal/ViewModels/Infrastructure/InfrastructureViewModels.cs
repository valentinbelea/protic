using System;
using System.Collections.Generic;
using DocumentPortal.Models.Infrastructure;
using DocumentPortal.Services.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace DocumentPortal.ViewModels.Infrastructure
{
    public static class InfrastructureTabs
    {
        public const string Rooms = "rooms";
        public const string Types = "types";
        public const string Buildings = "buildings";

        public static string Normalize(string? tab) => tab is Types or Buildings ? tab : Rooms;
    }

    public class InfrastructurePageModel
    {
        public string Tab { get; set; } = InfrastructureTabs.Rooms;
        public InfrastructurePermissions Permissions { get; set; } = null!;
        public RoomsTabModel? Rooms { get; set; }
        public IReadOnlyList<RoomTypeListItem>? Types { get; set; }
        public IReadOnlyList<BuildingListItem>? Buildings { get; set; }
    }

    public class RoomsTabModel
    {
        public RoomFilter Filter { get; set; } = new();
        public RoomListResult Result { get; set; } = null!;
        public IReadOnlyList<RoomTypeListItem> Types { get; set; } = Array.Empty<RoomTypeListItem>();
        public IReadOnlyList<BuildingListItem> Buildings { get; set; } = Array.Empty<BuildingListItem>();
    }

    /// <summary>Lists for the room forms (filled by the controller).</summary>
    public class RoomFormLists
    {
        [BindNever, ValidateNever]
        public IReadOnlyList<RoomType> Types { get; set; } = Array.Empty<RoomType>();
        [BindNever, ValidateNever]
        public IReadOnlyList<Building> Buildings { get; set; } = Array.Empty<Building>();
    }

    public class RoomFormModel : RoomFormLists
    {
        public int? Id { get; set; }
        public RoomInput Input { get; set; } = new();
        public string? RowVersion { get; set; }
        /// <summary>Copy of another room (the code is left empty).</summary>
        public string? DuplicateOf { get; set; }
    }

    public class RoomGenerationModel : RoomFormLists
    {
        public RoomGenerationInput Input { get; set; } = new();
        [BindNever, ValidateNever]
        public IReadOnlyList<GeneratedRoom>? Preview { get; set; }
    }

    public class BuildingFormModel
    {
        public int? Id { get; set; }
        public BuildingInput Input { get; set; } = new();
        public string? RowVersion { get; set; }
    }

    public class RoomTypeFormModel
    {
        public int? Id { get; set; }
        public RoomTypeInput Input { get; set; } = new();
        public string? RowVersion { get; set; }
        /// <summary>Form of a system type (platform administrator).</summary>
        public bool System { get; set; }
    }

    /// <summary>Deactivation of a building or an own room type that still has active rooms.</summary>
    public class DeactivateModel
    {
        public int Id { get; set; }
        [BindNever, ValidateNever]
        public string Controller { get; set; } = string.Empty;
        [BindNever, ValidateNever]
        public string Name { get; set; } = string.Empty;
        [BindNever]
        public int ActiveRooms { get; set; }
        public DependentRoomsAction Action { get; set; }
        public int? TargetId { get; set; }
        /// <summary>Possible targets for MoveRooms (other active buildings or types).</summary>
        [BindNever, ValidateNever]
        public IReadOnlyList<KeyValuePair<int, string>> Targets { get; set; } = Array.Empty<KeyValuePair<int, string>>();
        /// <summary>Buildings: moving the rooms may leave them without a building.</summary>
        public bool AllowNoTarget { get; set; }
    }

    public class TravelTimesModel
    {
        [BindNever, ValidateNever]
        public TravelTimeMatrix Matrix { get; set; } = null!;
        [BindNever]
        public bool CanEdit { get; set; }
        /// <summary>Posted values: key "a-b" (lower id first), empty = unknown.</summary>
        public Dictionary<string, string?> Minutes { get; set; } = new();
    }
}

namespace DocumentPortal.ViewModels.Infrastructure
{
    /// <summary>Button posted with fetch() (activate, delete...).</summary>
    public sealed record LiveButton(string Url, string Label, string Css = "btn-outline-secondary", string? Confirm = null);
}
