using System;
using System.Collections.Generic;
using System.Linq;
using DocumentPortal.Models.Curriculum;
using DocumentPortal.Services.Curriculum;
using DocumentPortal.Services.SchoolYears;

namespace DocumentPortal.ViewModels.Curriculum
{
    public static class CurriculumTabs
    {
        public const string Catalog = "catalog";
        public const string Institution = "institution";
        public const string Templates = "templates";
        public const string Standard = "standard";
        public const string Components = "components";
        public const string Areas = "areas";

        public static string Normalize(string? tab, bool admin) => admin
            ? tab is Standard or Components or Areas ? tab : Templates
            : tab == Institution ? Institution : Catalog;
    }

    /// <summary>Timetable › Curriculum plans (catalog, own templates) and Administration › Global framework plans.</summary>
    public class CurriculumPageModel
    {
        public bool IsAdmin { get; set; }
        public string Tab { get; set; } = CurriculumTabs.Catalog;
        public TemplateFilter Filter { get; set; } = new();
        public TemplateList? List { get; set; }
        public CurriculumPermissions Permissions { get; set; } = null!;
        public SchoolYearSelectionModel? Selection { get; set; }
        public string? SelectedYearName { get; set; }
        public StandardKind Kind { get; set; } = StandardKind.Subject;
        public IReadOnlyList<StandardItemRow> Standards { get; set; } = Array.Empty<StandardItemRow>();
        public IReadOnlyList<CurriculumCatalogEntry> Entries { get; set; } = Array.Empty<CurriculumCatalogEntry>();

        public TemplateScope Scope => IsAdmin ? TemplateScope.Global : Tab == CurriculumTabs.Institution ? TemplateScope.Institution : TemplateScope.NationalCatalog;
    }

    public static class StandardKinds
    {
        public static readonly StandardKind[] All =
        {
            StandardKind.Cycle, StandardKind.Track, StandardKind.Profile, StandardKind.Specialization, StandardKind.StudyRegime,
            StandardKind.Subject, StandardKind.EducationForm, StandardKind.TeachingLanguage
        };

        public static string Label(StandardKind kind) => kind switch
        {
            StandardKind.Cycle => "Education cycles",
            StandardKind.Track => "Tracks",
            StandardKind.Profile => "Profiles",
            StandardKind.Specialization => "Specializations",
            StandardKind.StudyRegime => "Study regimes",
            StandardKind.Subject => "Subjects",
            StandardKind.EducationForm => "Forms of education",
            StandardKind.TeachingLanguage => "Teaching languages",
            _ => kind.ToString()
        };

        public static StandardKind? ParentKind(StandardKind kind) => kind switch
        {
            StandardKind.Profile => StandardKind.Track,
            StandardKind.Specialization => StandardKind.Profile,
            _ => null
        };
    }

    public static class CurriculumLabels
    {
        public static string Status(CurriculumTemplateStatus status) => status switch
        {
            CurriculumTemplateStatus.Draft => "Draft",
            CurriculumTemplateStatus.Published => "Published",
            _ => "Archived"
        };

        public static string StatusCss(CurriculumTemplateStatus status) => status switch
        {
            CurriculumTemplateStatus.Draft => "cu-status--draft",
            CurriculumTemplateStatus.Published => "cu-status--published",
            _ => "cu-status--archived"
        };

        public static string Requirement(CurriculumRequirement r) => r == CurriculumRequirement.Optional ? "Optional (line)" : "Mandatory";

        public static string Mapping(MappingStatus s) => s switch
        {
            MappingStatus.AutoByCode => "Found by the standard code",
            MappingStatus.PreviouslyMapped => "Associated previously",
            MappingStatus.NeedsManual => "Needs a manual association",
            MappingStatus.Missing => "Missing in the institution",
            _ => "Ambiguous"
        };

        public static string MappingCss(MappingStatus s) => s switch
        {
            MappingStatus.AutoByCode or MappingStatus.PreviouslyMapped => "cu-map--ok",
            MappingStatus.NeedsManual => "cu-map--manual",
            MappingStatus.Missing => "cu-map--missing",
            _ => "cu-map--ambiguous"
        };

        public static string Grades(IEnumerable<byte> grades) => string.Join(", ", grades.OrderBy(g => g).Select(CurriculumTemplateService.GradeLabel));

        public static string SeedStatus(SeedStatus s) => s switch
        {
            Services.Curriculum.SeedStatus.New => "New in catalog",
            Services.Curriculum.SeedStatus.Existing => "Already exists",
            Services.Curriculum.SeedStatus.NewVersionAvailable => "New version available",
            Services.Curriculum.SeedStatus.ContentChanged => "Content changed",
            Services.Curriculum.SeedStatus.Incomplete => "Incomplete data",
            _ => "Validation error"
        };

        public static string Lifecycle(TemplateLifecycle l) => l switch
        {
            TemplateLifecycle.Current => "In force",
            TemplateLifecycle.Transitional => "Transitional",
            TemplateLifecycle.Upcoming => "Upcoming",
            TemplateLifecycle.Historical => "Historical",
            TemplateLifecycle.InReview => "Under review",
            _ => "Customized by the institution"
        };

        public static string LifecycleHint(TemplateLifecycle l) => l switch
        {
            TemplateLifecycle.Current => "Followed by the generation entering the entry grade in the reference school year.",
            TemplateLifecycle.Transitional => "No longer for the entering generation; still followed by generations in higher grades.",
            TemplateLifecycle.Upcoming => "Applies to later generations.",
            TemplateLifecycle.Historical => "Archived, or no generation in school follows it any more.",
            TemplateLifecycle.InReview => "Draft of the global catalog, not published yet.",
            _ => "Template of an institution, independent of the global catalog."
        };

        public static string LifecycleCss(TemplateLifecycle l) => "cu-lc cu-lc--" + l switch
        {
            TemplateLifecycle.Current => "current",
            TemplateLifecycle.Transitional => "transitional",
            TemplateLifecycle.Upcoming => "upcoming",
            TemplateLifecycle.Historical => "historical",
            TemplateLifecycle.InReview => "review",
            _ => "custom"
        };

        public static string SeedStatusCss(SeedStatus s) => s switch
        {
            Services.Curriculum.SeedStatus.New => "cu-seed--new",
            Services.Curriculum.SeedStatus.Existing => "cu-seed--existing",
            Services.Curriculum.SeedStatus.NewVersionAvailable or Services.Curriculum.SeedStatus.ContentChanged => "cu-seed--changed",
            _ => "cu-seed--error"
        };

        public static Services.ServiceMessage SeedAction(SeedAction a, int? version) => a switch
        {
            Services.Curriculum.SeedAction.Create => new("Create draft v{0}", version ?? 1),
            Services.Curriculum.SeedAction.CreateVersion => new("Create draft version v{0}", version ?? 1),
            Services.Curriculum.SeedAction.UpdateDraft => new("Update draft v{0}", version ?? 1),
            _ => new("No action")
        };
    }

    /// <summary>A row of the synchronization dialog (texts already localized).</summary>
    public sealed record SeedSyncRow(SeedEntry Entry, string StatusKey, string Action, IReadOnlyList<string> Messages, IReadOnlyList<string> Warnings, string? DetailsUrl);

    public sealed record SeedSyncFamily(SeedFamilyView View, IReadOnlyList<SeedSyncRow> Rows);

    public sealed record SeedSyncOrphan(SeedOrphan Orphan, string DetailsUrl);

    public sealed class SeedSyncModel
    {
        public IReadOnlyList<SeedSyncFamily> Families { get; init; } = Array.Empty<SeedSyncFamily>();
        public IReadOnlyList<SeedSyncOrphan> Orphans { get; init; } = Array.Empty<SeedSyncOrphan>();
        public IEnumerable<SeedSyncRow> Entries => Families.SelectMany(f => f.Rows);
    }

    public class TemplateFormModel
    {
        public int? Id { get; set; }
        public bool IsGlobal { get; set; }
        public TemplateInput Input { get; set; } = new();
        public TemplateLookups Lookups { get; set; } = null!;
        public bool IsTakenOver { get; set; }
    }

    public class ItemFormModel
    {
        public int TemplateId { get; set; }
        public int? ItemId { get; set; }
        public bool IsGlobal { get; set; }
        public ItemInput Input { get; set; } = new();
        public TemplateLookups Lookups { get; set; } = null!;
        public IReadOnlyList<byte> Grades { get; set; } = Array.Empty<byte>();
        public string TemplateName { get; set; } = string.Empty;
    }

    public class DuplicateFormModel
    {
        public int Id { get; set; }
        public DuplicateInput Input { get; set; } = new();
        public string SourceName { get; set; } = string.Empty;
    }

    public class CloseFormModel
    {
        public int Id { get; set; }
        public CloseApplicabilityInput Input { get; set; } = new();
        public string Name { get; set; } = string.Empty;
        public short? CurrentToCohort { get; set; }
        public short? CurrentEffectiveTo { get; set; }
    }

    public class VersionsModel
    {
        public int CurrentId { get; set; }
        public string Name { get; set; } = string.Empty;
        public IReadOnlyList<VersionRow> Rows { get; set; } = Array.Empty<VersionRow>();
    }

    public class TakeoverFormModel
    {
        public TakeoverInput Input { get; set; } = new();
        public TakeoverPreview? Preview { get; set; }
    }

    public class MappingsFormModel
    {
        public MappingsInput Input { get; set; } = new();
        public MappingPage Page { get; set; } = null!;
    }

    public class StandardFormModel
    {
        public int? Id { get; set; }
        public StandardItemInput Input { get; set; } = new();
        public IReadOnlyList<StandardNomenclatureItem> Parents { get; set; } = Array.Empty<StandardNomenclatureItem>();
    }

    public class EntryFormModel
    {
        public int? Id { get; set; }
        public bool Components { get; set; }
        public CatalogEntryInput Input { get; set; } = new();
    }
}
