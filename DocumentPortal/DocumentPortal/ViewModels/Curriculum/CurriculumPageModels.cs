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
