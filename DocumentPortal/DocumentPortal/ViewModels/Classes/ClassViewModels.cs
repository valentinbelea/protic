using System;
using System.Collections.Generic;
using System.Linq;
using DocumentPortal.Models.Classes;
using DocumentPortal.Services.Classes;
using DocumentPortal.Services.SchoolYears;
using DocumentPortal.Services.Shifts;

namespace DocumentPortal.ViewModels.Classes
{
    public static class ClassTabs
    {
        public const string Classes = "classes";
        public const string Groups = "groups";
        public const string Rooms = "rooms";

        public static string Normalize(string? tab) => tab is Groups or Rooms ? tab : Classes;
    }

    public static class ClassDisplay
    {
        /// <summary>Label of a floor (0 = ground floor).</summary>
        public static string? Floor(short? floor) => floor?.ToString();

        public static int Percent(int part, int total) => total <= 0 ? 0 : (int)Math.Round(100.0 * part / total);

        /// <summary>"8 classes · 230 students" style counters are built in the views; this keeps the level order of a list.</summary>
        public static IEnumerable<IGrouping<(int CycleId, string CycleName, string CycleColor), ClassItem>> ByCycle(IEnumerable<ClassItem> items) =>
            items.GroupBy(c => (c.CycleId, c.CycleName, c.CycleColor));
    }

    public sealed class ClassPageModel
    {
        public string Tab { get; init; } = ClassTabs.Classes;
        public ClassPermissions Permissions { get; init; } = new(false, false);
        public SchoolYearSelectionModel Selection { get; init; } = new(Array.Empty<SchoolYearOption>(), null);
        public ShiftYear? Year { get; init; }
        public ClassFilter Filter { get; init; } = new();
        public ClassListResult? List { get; set; }
        public ClassLookups Lookups { get; set; } = new();
        /// <summary>Tab Groups: the selected class and its sets.</summary>
        public int? SelectedClassId { get; set; }
        public ClassGroupsView? Groups { get; set; }
        public RoomBoard? Board { get; set; }

        public bool CanEdit => Permissions.CanManage && Year is { IsClosed: false };
    }

    public sealed class ClassFormModel
    {
        public int? Id { get; set; }
        public int YearId { get; set; }
        public string? RowVersion { get; set; }
        public ClassInput Input { get; set; } = new();
        /// <summary>Tab of the dialog shown first (general, structure, organization).</summary>
        public string? Section { get; set; }

        public ClassLookups Lookups { get; set; } = new();
        public ShiftYear? Year { get; set; }
        public StudentClass? Current { get; set; }
    }

    public sealed class GenerateFormModel
    {
        public int YearId { get; set; }
        public GenerateInput Input { get; set; } = new();

        public ShiftYear? Year { get; set; }
        public IReadOnlyList<GenerationLevel> Levels { get; set; } = Array.Empty<GenerationLevel>();
        public GenerationPreview? Preview { get; set; }
        public ClassLookups Lookups { get; set; } = new();
    }

    public sealed class PromotionFormModel
    {
        public int YearId { get; set; }
        public PromotionInput Input { get; set; } = new();

        public ShiftYear? Year { get; set; }
        public PromotionPreview? Preview { get; set; }
        public ClassLookups Lookups { get; set; } = new();
    }

    public sealed class GroupSetFormModel
    {
        public int? Id { get; set; }
        public int ClassId { get; set; }
        public string? RowVersion { get; set; }
        public GroupSetInput Input { get; set; } = new();

        public string? ClassName { get; set; }
        public IReadOnlyList<SubjectActivityOption> Activities { get; set; } = Array.Empty<SubjectActivityOption>();
        public IReadOnlyList<LookupSubject> Subjects { get; set; } = Array.Empty<LookupSubject>();
    }

    public sealed class GroupFormModel
    {
        public int? Id { get; set; }
        public int SetId { get; set; }
        public string? RowVersion { get; set; }
        public GroupInput Input { get; set; } = new();

        public string? SetName { get; set; }
        public string? ClassName { get; set; }
        public int ClassStudents { get; set; }
        public int OthersTotal { get; set; }
        public IReadOnlyList<LookupSubject> Subjects { get; set; } = Array.Empty<LookupSubject>();
    }

    public sealed class GenerateGroupsFormModel
    {
        public int ClassId { get; set; }
        public GenerateGroupsInput Input { get; set; } = new();

        public string? ClassName { get; set; }
        public int ClassStudents { get; set; }
        public IReadOnlyList<SubjectActivityOption> Activities { get; set; } = Array.Empty<SubjectActivityOption>();
        public IReadOnlyList<LookupSubject> Subjects { get; set; } = Array.Empty<LookupSubject>();
        public IReadOnlyList<LookupRoom> Rooms { get; set; } = Array.Empty<LookupRoom>();
        public IReadOnlyList<string> ExistingSets { get; set; } = Array.Empty<string>();
        public GroupGenerationPreview? Preview { get; set; }
        public IEnumerable<(int Id, string Name)> ActivityTypes =>
            Activities.Select(a => (a.ActivityTypeId, a.ActivityName)).Distinct().OrderBy(a => a.Item2);
    }
}
