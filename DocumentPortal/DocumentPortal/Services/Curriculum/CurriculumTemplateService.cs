using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Data.Configurations.Curriculum;
using DocumentPortal.Models.Curriculum;
using DocumentPortal.Models.Structure;
using DocumentPortal.Models.Subjects;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Curriculum;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Curriculum
{
    /// <summary>Where a list of templates comes from.</summary>
    public enum TemplateScope
    {
        /// <summary>Published global templates, as institutions see them.</summary>
        NationalCatalog,
        /// <summary>Templates of the active institution.</summary>
        Institution,
        /// <summary>All global templates (platform administration).</summary>
        Global
    }

    public sealed record TemplateCard(
        int Id, int? InstitutionId, string Code, string Name, int VersionNumber, CurriculumTemplateStatus Status,
        bool IsOfficial, bool IsModifiedFromSource,
        string? CycleCode, string? CycleName, string? TrackName, string? ProfileName, string? SpecializationName,
        string? RegimeName, string? FormName, string? LanguageName,
        IReadOnlyList<byte> Grades, short? FromCohort, short? ToCohort, short? EffectiveFrom, short? EffectiveTo, string Cohorts,
        string? SourceDocument, string? SourceUrl, int LineCount, DateTime LastUpdated, int VersionCount,
        string? SourceLabel, string? TakenOverAs, bool IsCompatible,
        TemplateLifecycle Lifecycle = TemplateLifecycle.Current, string? Order = null)
    {
        public string GroupCycle => CycleName ?? CycleCode ?? "—";
        public string GroupTrack => TrackName ?? "";
        public string GroupProfile => ProfileName ?? "";
    }

    public sealed record FilterOption(string Code, string Name, string? ParentCode = null);

    /// <summary>Situation of a template in a school year (the reference year of the list).</summary>
    public enum TemplateLifecycle
    {
        /// <summary>Published; the generation entering the entry grade this year follows it.</summary>
        Current = 1,
        /// <summary>Published; no longer for the entering generation, still followed by generations in higher grades.</summary>
        Transitional = 2,
        /// <summary>Published; applies to later generations only.</summary>
        Upcoming = 3,
        /// <summary>Archived, or no generation in school follows it any more.</summary>
        Historical = 4,
        /// <summary>Global draft (being transcribed or checked).</summary>
        InReview = 5,
        /// <summary>A template of an institution (its own or a copy it adapted).</summary>
        Custom = 6
    }

    public sealed class TemplateList
    {
        public IReadOnlyList<TemplateCard> Items { get; init; } = Array.Empty<TemplateCard>();
        public int Total { get; init; }
        public IReadOnlyList<FilterOption> Cycles { get; init; } = Array.Empty<FilterOption>();
        public IReadOnlyList<FilterOption> Tracks { get; init; } = Array.Empty<FilterOption>();
        public IReadOnlyList<FilterOption> Profiles { get; init; } = Array.Empty<FilterOption>();
        public IReadOnlyList<FilterOption> Specializations { get; init; } = Array.Empty<FilterOption>();
        public IReadOnlyList<FilterOption> Regimes { get; init; } = Array.Empty<FilterOption>();
        /// <summary>Ministerial orders of the templates (number/year).</summary>
        public IReadOnlyList<string> Orders { get; init; } = Array.Empty<string>();
        public int? SelectedYearStart { get; init; }
        /// <summary>School year (start year) the situations of the templates refer to.</summary>
        public int ReferenceYear { get; init; }
    }

    public sealed record HoursCell(int? Id, decimal? Weekly, decimal? Min, decimal? Max, short? Annual)
    {
        public string Text
        {
            get
            {
                var parts = new List<string>();
                if (Weekly != null) parts.Add(CurriculumText.Hours(Weekly));
                if (Min != null || Max != null) parts.Add($"({CurriculumText.Hours(Min)}–{CurriculumText.Hours(Max)})");
                if (Annual != null) parts.Add($"{Annual}/an");
                return string.Join(" ", parts);
            }
        }
    }

    public sealed record ItemRow(
        int Id, string? AreaName, int? AreaId, string? ComponentCode, string? ComponentName, int? ComponentId,
        int? StandardSubjectId, string? StandardSubjectName, int? SubjectId, string? SubjectName, string? Label,
        int? ActivityTypeId, string? ActivityName, CurriculumRequirement Requirement, int DisplayOrder, string? Notes,
        IReadOnlyDictionary<byte, HoursCell> Hours, string RowVersion, string? TeacherGroup = null)
    {
        public string Title => SubjectName ?? StandardSubjectName ?? Label ?? "—";
    }

    public sealed record VersionRow(int Id, int VersionNumber, CurriculumTemplateStatus Status, bool IsOfficial, string Cohorts,
        DateTime? PublishedAt, DateTime LastUpdated, int? PreviousVersionId);

    public sealed class TemplateDetail
    {
        public CurriculumTemplate Template { get; init; } = null!;
        public TemplateCard Card { get; init; } = null!;
        public IReadOnlyList<CurriculumTemplateGrade> Grades { get; init; } = Array.Empty<CurriculumTemplateGrade>();
        public IReadOnlyList<ItemRow> Items { get; init; } = Array.Empty<ItemRow>();
        public IReadOnlyList<VersionRow> Versions { get; init; } = Array.Empty<VersionRow>();
        public IReadOnlyList<ServiceMessage> Problems { get; init; } = Array.Empty<ServiceMessage>();
        public string? SourceTemplateLabel { get; init; }
        public bool IsGlobal => Template.InstitutionId == null;
        public bool CanEdit { get; init; }
        public bool CanPublish { get; init; }
        public bool CanArchive { get; init; }
        public bool CanNewVersion { get; init; }
        public bool CanDuplicate { get; init; }
        public bool CanDelete { get; init; }
        public bool CanTakeOver { get; init; }
        public bool CanMarkOfficial { get; init; }
        public bool CanCloseApplicability { get; init; }
        /// <summary>Hours per grade of the whole template (mandatory lines; intervals counted at their minimum).</summary>
        public IReadOnlyDictionary<byte, decimal> Totals { get; init; } = new Dictionary<byte, decimal>();
    }

    public sealed record LocalOption(int Id, string Code, string Name, bool IsActive, int? ParentId = null, int? StandardItemId = null,
        byte? GradeFrom = null, byte? GradeTo = null);

    /// <summary>Choices of the template dialogs.</summary>
    public sealed class TemplateLookups
    {
        public StandardLookup Standard { get; init; } = null!;
        public IReadOnlyList<CurriculumComponent> Components { get; init; } = Array.Empty<CurriculumComponent>();
        public IReadOnlyList<CurriculumArea> Areas { get; init; } = Array.Empty<CurriculumArea>();
        public IReadOnlyList<LocalOption> Cycles { get; init; } = Array.Empty<LocalOption>();
        public IReadOnlyList<LocalOption> Tracks { get; init; } = Array.Empty<LocalOption>();
        public IReadOnlyList<LocalOption> Profiles { get; init; } = Array.Empty<LocalOption>();
        public IReadOnlyList<LocalOption> Specializations { get; init; } = Array.Empty<LocalOption>();
        public IReadOnlyList<LocalOption> Regimes { get; init; } = Array.Empty<LocalOption>();
        public IReadOnlyList<LocalOption> Subjects { get; init; } = Array.Empty<LocalOption>();
        public IReadOnlyList<LocalOption> ActivityTypes { get; init; } = Array.Empty<LocalOption>();
    }

    public interface ICurriculumTemplateService
    {
        CurriculumPermissions Permissions { get; }
        Task<TemplateList> ListAsync(TemplateScope scope, TemplateFilter filter, int? selectedYearStart = null);
        Task<ServiceResult<TemplateDetail>> GetAsync(int id);
        Task<TemplateLookups> GetLookupsAsync(bool global);
        Task<ServiceResult<int>> CreateAsync(bool global, TemplateInput input);
        Task<ServiceResult> UpdateAsync(int id, TemplateInput input);
        Task<ServiceResult<int>> SaveItemAsync(int templateId, int? itemId, ItemInput input);
        Task<ServiceResult> DeleteItemAsync(int itemId);
        Task<IReadOnlyList<ServiceMessage>> CheckPublishAsync(int id);
        /// <summary>Publishes a Draft; with <paramref name="markOfficial"/> (global templates) also marks it official, in the same transaction.</summary>
        Task<ServiceResult> PublishAsync(int id, bool markOfficial = false);
        Task<ServiceResult> ArchiveAsync(int id);
        Task<ServiceResult<int>> NewVersionAsync(int id);
        Task<ServiceResult<int>> DuplicateAsync(int id, DuplicateInput input);
        Task<ServiceResult> DeleteAsync(int id);
        Task<ServiceResult> SetOfficialAsync(int id, bool official);
        Task<ServiceResult> CloseApplicabilityAsync(int id, CloseApplicabilityInput input);
        Task<ServiceResult<IReadOnlyList<VersionRow>>> GetVersionsAsync(int id);
        TemplateInput ToInput(CurriculumTemplate t);
    }

    public class CurriculumTemplateService : ICurriculumTemplateService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        private readonly ICurriculumValidationService? _validation;

        public CurriculumTemplateService(ApplicationDbContext db, ITenantContext tenant, ICurriculumValidationService? validation = null)
        {
            _db = db;
            _tenant = tenant;
            _validation = validation;
        }

        public CurriculumPermissions Permissions => CurriculumPermissions.For(_tenant);

        private int? InstitutionId => _tenant.InstitutionId;

        // ------------------------------------------------------------------ listing

        public async Task<TemplateList> ListAsync(TemplateScope scope, TemplateFilter filter, int? selectedYearStart = null)
        {
            var p = Permissions;
            IQueryable<CurriculumTemplate> q = _db.CurriculumTemplates.AsNoTracking().Include(t => t.Grades);
            switch (scope)
            {
                case TemplateScope.NationalCatalog:
                    if (!p.CanView && !p.CanManageGlobal) return new TemplateList();
                    q = q.Where(t => t.InstitutionId == null && t.Status == CurriculumTemplateStatus.Published);
                    break;
                case TemplateScope.Institution:
                    if (!p.CanView || InstitutionId == null) return new TemplateList();
                    q = q.Where(t => t.InstitutionId == InstitutionId);
                    break;
                default:
                    if (!p.CanManageGlobal) return new TemplateList();
                    q = q.Where(t => t.InstitutionId == null);
                    break;
            }
            var templates = await q.ToListAsync();
            var std = await StandardLookup.LoadAsync(_db);
            var reference = filter.SchoolYear ?? selectedYearStart ?? CurrentSchoolYearStart(DateTime.Today);
            var byIdAll = templates.ToDictionary(t => t.Id);
            var cards = (await CardsAsync(templates, std, selectedYearStart))
                .Select(c => c with { Lifecycle = LifecycleOf(byIdAll[c.Id], reference), Order = OrderOf(byIdAll[c.Id]) }).ToList();

            IEnumerable<TemplateCard> items = cards;
            var text = filter.Q?.Trim();
            if (!string.IsNullOrEmpty(text))
                items = items.Where(c => c.Code.Contains(text, StringComparison.OrdinalIgnoreCase) || c.Name.Contains(text, StringComparison.OrdinalIgnoreCase));
            var byId = templates.ToDictionary(t => t.Id);
            bool Is(string? value, string? wanted) => string.IsNullOrEmpty(wanted) || string.Equals(value, wanted, StringComparison.OrdinalIgnoreCase);
            items = items.Where(c => Is(byId[c.Id].EducationCycleCode, filter.Cycle) && Is(byId[c.Id].EducationTrackCode, filter.Track)
                                     && Is(byId[c.Id].ProfileCode, filter.Profile) && Is(byId[c.Id].SpecializationCode, filter.Specialization)
                                     && Is(byId[c.Id].StudyRegimeCode, filter.Regime));
            if (filter.Grade != null) items = items.Where(c => c.Grades.Contains(filter.Grade.Value));
            if (filter.Cohort != null)
                items = items.Where(c => (c.FromCohort == null || c.FromCohort <= filter.Cohort) && (c.ToCohort == null || c.ToCohort >= filter.Cohort));
            if (filter.SchoolYear != null) items = items.Where(c => AppliesIn(byId[c.Id], filter.SchoolYear.Value));
            if (filter.Compatible && selectedYearStart != null) items = items.Where(c => c.IsCompatible);
            if (!string.IsNullOrWhiteSpace(filter.Order)) items = items.Where(c => string.Equals(c.Order, filter.Order.Trim(), StringComparison.OrdinalIgnoreCase));
            if (Enum.TryParse<TemplateLifecycle>(filter.Lifecycle, true, out var lifecycle) && Enum.IsDefined(lifecycle))
                items = items.Where(c => c.Lifecycle == lifecycle);
            items = filter.Official switch
            {
                "official" => items.Where(c => c.IsOfficial),
                "unofficial" => items.Where(c => !c.IsOfficial),
                _ => items
            };
            items = filter.Status switch
            {
                "draft" => items.Where(c => c.Status == CurriculumTemplateStatus.Draft),
                "published" => items.Where(c => c.Status == CurriculumTemplateStatus.Published),
                "archived" => items.Where(c => c.Status == CurriculumTemplateStatus.Archived),
                "current" => items.Where(c => c.Status != CurriculumTemplateStatus.Archived),
                _ => items
            };
            items = filter.Sort switch
            {
                "name" => items.OrderBy(c => c.Name),
                "updated" => items.OrderByDescending(c => c.LastUpdated),
                "status" => items.OrderBy(c => c.Status).ThenBy(c => c.Code),
                _ => items.OrderBy(c => c.GroupCycle).ThenBy(c => c.GroupTrack).ThenBy(c => c.GroupProfile).ThenBy(c => c.Code).ThenByDescending(c => c.VersionNumber)
            };

            FilterOption Opt(StandardNomenclatureItem i) => new(i.Code, i.Name, i.ParentId != null && std.ById.TryGetValue(i.ParentId.Value, out var parent) ? parent.Code : null);
            return new TemplateList
            {
                Items = items.ToList(), Total = cards.Count, SelectedYearStart = selectedYearStart, ReferenceYear = reference,
                Orders = cards.Where(c => c.Order != null).Select(c => c.Order!).Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(o => o.Length > 5 ? o[^4..] : o, StringComparer.Ordinal).ThenBy(o => o, StringComparer.Ordinal).ToList(),
                Cycles = std.OfKind(StandardKind.Cycle).Select(Opt).ToList(),
                Tracks = std.OfKind(StandardKind.Track).Select(Opt).ToList(),
                Profiles = std.OfKind(StandardKind.Profile).Select(Opt).ToList(),
                Specializations = std.OfKind(StandardKind.Specialization).Select(Opt).ToList(),
                Regimes = std.OfKind(StandardKind.StudyRegime).Select(Opt).ToList()
            };
        }

        /// <summary>
        /// A published global template of another family eligible for the same classes as t: same cycle, track, profile,
        /// specialization, regime, form and language (an empty characteristic means "any"), intersecting generations, calendar
        /// validity and grades. Versions of the same family are left to the versioning (a new version replaces the old one).
        /// </summary>
        public static async Task<CurriculumTemplate?> FindOverlapAsync(ApplicationDbContext db, CurriculumTemplate t, IEnumerable<byte> templateGrades)
        {
            var others = await db.CurriculumTemplates.AsNoTracking().Include(x => x.Grades)
                .Where(x => x.InstitutionId == null && x.Id != t.Id && x.Code != t.Code && x.Status == CurriculumTemplateStatus.Published
                            && x.EducationCycleCode == t.EducationCycleCode && x.EducationFormCode == t.EducationFormCode)
                .ToListAsync();
            static bool Same(string? a, string? b) => a == null || b == null || string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
            static bool Intersect(short? from1, short? to1, short? from2, short? to2) =>
                (from1 ?? short.MinValue) <= (to2 ?? short.MaxValue) && (from2 ?? short.MinValue) <= (to1 ?? short.MaxValue);
            var grades = templateGrades.ToHashSet();
            return others.FirstOrDefault(o => Same(o.EducationTrackCode, t.EducationTrackCode) && Same(o.ProfileCode, t.ProfileCode)
                && Same(o.SpecializationCode, t.SpecializationCode) && string.Equals(o.StudyRegimeCode, t.StudyRegimeCode, StringComparison.OrdinalIgnoreCase)
                && Same(o.TeachingLanguageCode, t.TeachingLanguageCode) && o.EntryGradeNumber == t.EntryGradeNumber
                && Intersect(o.ApplicableFromCohortYear, o.ApplicableToCohortYear, t.ApplicableFromCohortYear, t.ApplicableToCohortYear)
                && Intersect(o.EffectiveFromSchoolYear, o.EffectiveToSchoolYear, t.EffectiveFromSchoolYear, t.EffectiveToSchoolYear)
                && o.Grades.Any(g => grades.Contains(g.GradeNumber)));
        }

        /// <summary>Start year of the school year of a date (a school year starts on 1 September).</summary>
        public static int CurrentSchoolYearStart(DateTime date) => date.Month >= 9 ? date.Year : date.Year - 1;

        /// <summary>The ministerial order of the source document: "number/year" (e.g. "4350/2025"), or the number alone.</summary>
        public static string? OrderOf(CurriculumTemplate t)
        {
            var number = t.SourceDocumentNumber?.Trim();
            if (string.IsNullOrEmpty(number)) return null;
            return t.SourceDocumentDate == null || number.Contains('/') ? number : $"{number}/{t.SourceDocumentDate.Value.Year}";
        }

        /// <summary>
        /// Situation of a template in a school year: an institution's template is custom, a global draft is in review, an archived
        /// version historical; a published one is current when the generation entering its entry grade that year follows it,
        /// transitional when only generations in higher grades still do, upcoming when it starts later, historical otherwise.
        /// </summary>
        public static TemplateLifecycle LifecycleOf(CurriculumTemplate t, int yearStart)
        {
            if (t.InstitutionId != null) return TemplateLifecycle.Custom;
            if (t.Status == CurriculumTemplateStatus.Draft) return TemplateLifecycle.InReview;
            if (t.Status == CurriculumTemplateStatus.Archived) return TemplateLifecycle.Historical;
            var e = EligibilityTemplate.Of(t);
            bool Applies(byte grade) => CurriculumTemplateEligibilityService.EvaluateStatic(e, new EligibilityQuery
            {
                SchoolYearStartYear = yearStart, GradeNumber = grade, CycleCode = t.EducationCycleCode, TrackCode = t.EducationTrackCode,
                ProfileCode = t.ProfileCode, SpecializationCode = t.SpecializationCode, StudyRegimeCode = t.StudyRegimeCode,
                EducationFormCode = t.EducationFormCode, TeachingLanguageCode = t.TeachingLanguageCode, IncludeUnpublished = true
            }).IsEligible;
            if (t.Grades.Any(g => g.GradeNumber == t.EntryGradeNumber) && Applies(t.EntryGradeNumber)) return TemplateLifecycle.Current;
            if (t.Grades.Any(g => Applies(g.GradeNumber))) return TemplateLifecycle.Transitional;
            if (t.ApplicableFromCohortYear > yearStart || t.EffectiveFromSchoolYear > yearStart) return TemplateLifecycle.Upcoming;
            return TemplateLifecycle.Historical;
        }

        /// <summary>At least one grade of the template applies in the school year (generation and calendar validity).</summary>
        public static bool AppliesIn(CurriculumTemplate t, int yearStart)
        {
            var e = EligibilityTemplate.Of(t);
            return t.Grades.Any(g => CurriculumTemplateEligibilityService.EvaluateStatic(e, new EligibilityQuery
            {
                SchoolYearStartYear = yearStart, GradeNumber = g.GradeNumber, CycleCode = t.EducationCycleCode, TrackCode = t.EducationTrackCode,
                ProfileCode = t.ProfileCode, SpecializationCode = t.SpecializationCode, StudyRegimeCode = t.StudyRegimeCode,
                EducationFormCode = t.EducationFormCode, TeachingLanguageCode = t.TeachingLanguageCode, IncludeUnpublished = true
            }).IsEligible);
        }

        private async Task<List<TemplateCard>> CardsAsync(IReadOnlyList<CurriculumTemplate> templates, StandardLookup std, int? yearStart)
        {
            var ids = templates.Select(t => t.Id).ToList();
            var lineCounts = await _db.CurriculumTemplateItems.AsNoTracking().Where(i => ids.Contains(i.CurriculumTemplateId))
                .GroupBy(i => i.CurriculumTemplateId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
            var families = templates.GroupBy(t => (t.InstitutionId, t.Code.ToUpperInvariant())).ToDictionary(g => g.Key, g => g.Count());
            var sourceIds = templates.Where(t => t.SourceTemplateId != null).Select(t => t.SourceTemplateId!.Value).Distinct().ToList();
            var sources = await _db.CurriculumTemplates.AsNoTracking().Where(t => sourceIds.Contains(t.Id))
                .Select(t => new { t.Id, t.Code, t.VersionNumber, t.IsOfficial, t.InstitutionId }).ToDictionaryAsync(t => t.Id);
            // Catalog: versions already taken over by the active institution.
            var taken = new Dictionary<int, string>();
            if (InstitutionId != null && templates.Any(t => t.InstitutionId == null))
            {
                var copies = await _db.CurriculumTemplates.AsNoTracking()
                    .Where(t => t.InstitutionId == InstitutionId && t.SourceTemplateId != null && ids.Contains(t.SourceTemplateId.Value))
                    .Select(t => new { Source = t.SourceTemplateId!.Value, t.Code, t.VersionNumber }).ToListAsync();
                foreach (var c in copies) taken[c.Source] = $"{c.Code} v{c.VersionNumber}";
            }
            var local = await LocalNamesAsync(templates);

            return templates.Select(t =>
            {
                string? StdName(StandardKind kind, string? code) => std.Find(kind, code)?.Name ?? code;
                static string? N(Dictionary<int, string> names, int? id) => id != null && names.TryGetValue(id.Value, out var n) ? n : null;
                var source = t.SourceTemplateId != null && sources.TryGetValue(t.SourceTemplateId.Value, out var s)
                    ? $"{s.Code} v{s.VersionNumber}" : null;
                return new TemplateCard(
                    t.Id, t.InstitutionId, t.Code, t.Name, t.VersionNumber, t.Status, t.IsOfficial, t.IsModifiedFromSource,
                    t.EducationCycleCode,
                    N(local.Cycles, t.EducationCycleId) ?? StdName(StandardKind.Cycle, t.EducationCycleCode),
                    N(local.Tracks, t.EducationTrackId) ?? StdName(StandardKind.Track, t.EducationTrackCode),
                    N(local.Profiles, t.ProfileId) ?? StdName(StandardKind.Profile, t.ProfileCode),
                    N(local.Specializations, t.SpecializationId) ?? StdName(StandardKind.Specialization, t.SpecializationCode),
                    N(local.Regimes, t.StudyRegimeId) ?? StdName(StandardKind.StudyRegime, t.StudyRegimeCode),
                    StdName(StandardKind.EducationForm, t.EducationFormCode),
                    StdName(StandardKind.TeachingLanguage, t.TeachingLanguageCode),
                    t.Grades.Select(g => g.GradeNumber).OrderBy(g => g).ToList(),
                    t.ApplicableFromCohortYear, t.ApplicableToCohortYear, t.EffectiveFromSchoolYear, t.EffectiveToSchoolYear,
                    CurriculumTemplateEligibilityService.Cohorts(t.ApplicableFromCohortYear, t.ApplicableToCohortYear),
                    SourceDocument(t), t.SourceUrl, lineCounts.GetValueOrDefault(t.Id),
                    t.UpdatedAt ?? t.PublishedAt ?? t.CreatedAt, families[(t.InstitutionId, t.Code.ToUpperInvariant())],
                    source, taken.GetValueOrDefault(t.Id),
                    yearStart != null && AppliesIn(t, yearStart.Value));
            }).ToList();
        }

        public static string? SourceDocument(CurriculumTemplate t)
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(t.SourceDocumentName)) parts.Add(t.SourceDocumentName!);
            if (!string.IsNullOrWhiteSpace(t.SourceDocumentNumber))
                parts.Add(t.SourceDocumentDate != null ? $"nr. {t.SourceDocumentNumber}/{t.SourceDocumentDate:dd.MM.yyyy}" : $"nr. {t.SourceDocumentNumber}");
            else if (t.SourceDocumentDate != null) parts.Add($"{t.SourceDocumentDate:dd.MM.yyyy}");
            if (!string.IsNullOrWhiteSpace(t.SourceAnnex)) parts.Add(t.SourceAnnex!);
            return parts.Count == 0 ? null : string.Join(", ", parts);
        }

        /// <summary>Names of the own nomenclature referenced by institutional templates.</summary>
        private async Task<LocalNameMap> LocalNamesAsync(IReadOnlyList<CurriculumTemplate> templates)
        {
            var map = new LocalNameMap();
            if (InstitutionId == null || templates.All(t => t.InstitutionId == null)) return map;
            foreach (var c in await _db.EducationCycles.AsNoTracking().Select(x => new { x.Id, x.Name }).ToListAsync()) map.Cycles[c.Id] = c.Name;
            foreach (var c in await _db.EducationTracks.AsNoTracking().Select(x => new { x.Id, x.Name }).ToListAsync()) map.Tracks[c.Id] = c.Name;
            foreach (var c in await _db.Profiles.AsNoTracking().Select(x => new { x.Id, x.Name }).ToListAsync()) map.Profiles[c.Id] = c.Name;
            foreach (var c in await _db.Specializations.AsNoTracking().Select(x => new { x.Id, x.Name }).ToListAsync()) map.Specializations[c.Id] = c.Name;
            foreach (var c in await _db.StudyRegimes.AsNoTracking().Select(x => new { x.Id, x.Name }).ToListAsync()) map.Regimes[c.Id] = c.Name;
            return map;
        }

        // ------------------------------------------------------------------ detail

        public async Task<ServiceResult<TemplateDetail>> GetAsync(int id)
        {
            var p = Permissions;
            var t = await _db.CurriculumTemplates.AsNoTracking()
                .Include(x => x.Grades)
                .Include(x => x.Items).ThenInclude(i => i.Hours)
                .Include(x => x.Items).ThenInclude(i => i.Area)
                .Include(x => x.Items).ThenInclude(i => i.Component)
                .Include(x => x.Items).ThenInclude(i => i.StandardSubject)
                .Include(x => x.Items).ThenInclude(i => i.Subject)
                .Include(x => x.Items).ThenInclude(i => i.ActivityType)
                .AsSplitQuery()
                .FirstOrDefaultAsync(x => x.Id == id);
            if (t == null || !CanSee(t, p)) return ServiceResult<TemplateDetail>.NotFound();

            var std = await StandardLookup.LoadAsync(_db);
            var card = (await CardsAsync(new[] { t }, std, null)).Single();
            var grades = t.Grades.OrderBy(g => g.DisplayOrder).ThenBy(g => g.GradeNumber).ToList();
            var gradeById = grades.ToDictionary(g => g.Id);
            var items = t.Items.OrderBy(i => i.DisplayOrder).ThenBy(i => i.Id).Select(i => new ItemRow(
                i.Id, i.Area?.Name, i.CurriculumAreaId, i.Component?.Code, i.Component?.Name, i.CurriculumComponentId,
                i.StandardSubjectId, i.StandardSubject?.Name, i.SubjectId, i.Subject?.Name, i.Label,
                i.ActivityTypeId, i.ActivityType?.Name, i.Requirement, i.DisplayOrder, i.Notes,
                i.Hours.Where(h => gradeById.ContainsKey(h.CurriculumTemplateGradeId))
                    .ToDictionary(h => gradeById[h.CurriculumTemplateGradeId].GradeNumber, h => new HoursCell(h.Id, h.WeeklyHours, h.MinWeeklyHours, h.MaxWeeklyHours, h.AnnualHours)),
                Convert.ToBase64String(i.RowVersion), i.TeacherGroupCode)).ToList();
            var totals = grades.ToDictionary(g => g.GradeNumber, g => items.Where(i => i.Requirement == CurriculumRequirement.Mandatory)
                .Sum(i => i.Hours.TryGetValue(g.GradeNumber, out var h) ? h.Weekly ?? h.Min ?? 0m : 0m));

            var versions = (await GetVersionsInternalAsync(t)).ToList();
            var isLatest = versions.All(v => v.VersionNumber <= t.VersionNumber);
            var hasDraft = versions.Any(v => v.Status == CurriculumTemplateStatus.Draft);
            var dependents = await _db.CurriculumTemplates.IgnoreQueryFilters().AnyAsync(x => x.SourceTemplateId == t.Id || x.PreviousVersionId == t.Id);
            string? sourceLabel = null;
            if (t.SourceTemplateId != null)
            {
                var s = await _db.CurriculumTemplates.AsNoTracking().Where(x => x.Id == t.SourceTemplateId)
                    .Select(x => new { x.Code, x.VersionNumber, x.IsOfficial, x.Name, x.InstitutionId }).FirstOrDefaultAsync();
                if (s != null) sourceLabel = $"{s.Code} v{s.VersionNumber} – {s.Name}";
            }
            var draft = t.Status == CurriculumTemplateStatus.Draft;
            var edit = p.CanEdit(t.InstitutionId);
            var takenOver = InstitutionId != null && t.InstitutionId == null
                && await _db.CurriculumTemplates.AnyAsync(x => x.InstitutionId == InstitutionId && x.SourceTemplateId == t.Id);
            return ServiceResult<TemplateDetail>.Ok(new TemplateDetail
            {
                Template = t, Card = card, Grades = grades, Items = items, Versions = versions, Totals = totals,
                Problems = draft ? Validate(t, std, null) : Array.Empty<ServiceMessage>(),
                SourceTemplateLabel = sourceLabel,
                CanEdit = draft && edit,
                CanPublish = draft && p.CanPublishScope(t.InstitutionId),
                CanArchive = t.Status == CurriculumTemplateStatus.Published && edit,
                CanNewVersion = t.Status != CurriculumTemplateStatus.Draft && edit && isLatest && !hasDraft,
                CanDuplicate = edit,
                CanDelete = draft && edit && !dependents,
                CanTakeOver = t.InstitutionId == null && t.Status == CurriculumTemplateStatus.Published && p.CanManage && !takenOver,
                CanMarkOfficial = t.InstitutionId == null && p.CanManageGlobal && t.Status != CurriculumTemplateStatus.Archived,
                CanCloseApplicability = t.Status == CurriculumTemplateStatus.Published && edit
            });
        }

        /// <summary>Institutions see their own templates and the published global ones; the platform administrator every global one.</summary>
        private bool CanSee(CurriculumTemplate t, CurriculumPermissions p) => IsVisible(t, p, InstitutionId);

        internal static bool IsVisible(CurriculumTemplate t, CurriculumPermissions p, int? institutionId) =>
            t.InstitutionId == null
                ? t.Status == CurriculumTemplateStatus.Published && (p.CanView || p.CanManageGlobal) || p.CanManageGlobal
                : t.InstitutionId == institutionId && p.CanView;

        /// <summary>Kind of a cell given by its values (lines entered in the line form or imported).</summary>
        public static CurriculumValueKind KindOf(decimal? weekly, decimal? min, decimal? max, short? annual) =>
            min != null || max != null ? CurriculumValueKind.Range
            : weekly == null && annual != null ? CurriculumValueKind.Annual
            : CurriculumValueKind.Fixed;

        public async Task<ServiceResult<IReadOnlyList<VersionRow>>> GetVersionsAsync(int id)
        {
            var t = await _db.CurriculumTemplates.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (t == null || !CanSee(t, Permissions)) return ServiceResult<IReadOnlyList<VersionRow>>.NotFound();
            return ServiceResult<IReadOnlyList<VersionRow>>.Ok(await GetVersionsInternalAsync(t));
        }

        private async Task<IReadOnlyList<VersionRow>> GetVersionsInternalAsync(CurriculumTemplate t)
        {
            var code = t.Code;
            var rows = await _db.CurriculumTemplates.AsNoTracking()
                .Where(x => x.InstitutionId == t.InstitutionId && x.Code == code)
                .OrderByDescending(x => x.VersionNumber).ToListAsync();
            // Institutions see only the published (or archived) global versions, never the drafts of the catalog.
            if (t.InstitutionId == null && !Permissions.CanManageGlobal) rows = rows.Where(x => x.Status != CurriculumTemplateStatus.Draft).ToList();
            return rows.Select(x => new VersionRow(x.Id, x.VersionNumber, x.Status, x.IsOfficial,
                CurriculumTemplateEligibilityService.Cohorts(x.ApplicableFromCohortYear, x.ApplicableToCohortYear),
                x.PublishedAt, x.UpdatedAt ?? x.PublishedAt ?? x.CreatedAt, x.PreviousVersionId)).ToList();
        }

        // ------------------------------------------------------------------ lookups

        public async Task<TemplateLookups> GetLookupsAsync(bool global)
        {
            var std = await StandardLookup.LoadAsync(_db);
            var components = await _db.CurriculumComponents.AsNoTracking().OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).ToListAsync();
            var areas = await _db.CurriculumAreas.AsNoTracking().OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).ToListAsync();
            var activities = await _db.ActivityTypes.AsNoTracking()
                .Where(a => global ? a.InstitutionId == null : true)
                .OrderBy(a => a.DisplayOrder).ThenBy(a => a.Name)
                .Select(a => new LocalOption(a.Id, a.Code, a.Name, a.IsActive, null, null, null, null)).ToListAsync();
            if (global || InstitutionId == null)
                return new TemplateLookups { Standard = std, Components = components, Areas = areas, ActivityTypes = activities };
            return new TemplateLookups
            {
                Standard = std, Components = components, Areas = areas, ActivityTypes = activities,
                Cycles = await _db.EducationCycles.AsNoTracking().OrderBy(x => x.DisplayOrder)
                    .Select(x => new LocalOption(x.Id, x.Code, x.Name, x.IsActive, null, x.StandardItemId, x.GradeFrom, x.GradeTo)).ToListAsync(),
                Tracks = await _db.EducationTracks.AsNoTracking().OrderBy(x => x.DisplayOrder)
                    .Select(x => new LocalOption(x.Id, x.Code, x.Name, x.IsActive, null, x.StandardItemId, null, null)).ToListAsync(),
                Profiles = await _db.Profiles.AsNoTracking().OrderBy(x => x.DisplayOrder)
                    .Select(x => new LocalOption(x.Id, x.Code, x.Name, x.IsActive, x.EducationTrackId, x.StandardItemId, null, null)).ToListAsync(),
                Specializations = await _db.Specializations.AsNoTracking().OrderBy(x => x.DisplayOrder)
                    .Select(x => new LocalOption(x.Id, x.Code, x.Name, x.IsActive, x.ProfileId, x.StandardItemId, null, null)).ToListAsync(),
                Regimes = await _db.StudyRegimes.AsNoTracking().OrderBy(x => x.DisplayOrder)
                    .Select(x => new LocalOption(x.Id, x.Code, x.Name, x.IsActive, null, x.StandardItemId, null, null)).ToListAsync(),
                Subjects = await _db.Subjects.AsNoTracking().OrderBy(x => x.Name)
                    .Select(x => new LocalOption(x.Id, x.Code, x.Name, x.IsActive, null, x.StandardItemId, null, null)).ToListAsync()
            };
        }

        // ------------------------------------------------------------------ header

        public TemplateInput ToInput(CurriculumTemplate t) => new()
        {
            Code = t.Code, Name = t.Name, Description = t.Description,
            CycleCode = t.EducationCycleCode, TrackCode = t.EducationTrackCode, ProfileCode = t.ProfileCode,
            SpecializationCode = t.SpecializationCode, StudyRegimeCode = t.StudyRegimeCode,
            CycleId = t.EducationCycleId, TrackId = t.EducationTrackId, ProfileId = t.ProfileId, SpecializationId = t.SpecializationId,
            StudyRegimeId = t.StudyRegimeId, EducationFormCode = t.EducationFormCode, TeachingLanguageCode = t.TeachingLanguageCode,
            EntryGradeNumber = t.EntryGradeNumber, Grades = t.Grades.Select(g => g.GradeNumber).OrderBy(g => g).ToList(),
            ApplicableFromCohortYear = t.ApplicableFromCohortYear, ApplicableToCohortYear = t.ApplicableToCohortYear,
            EffectiveFromSchoolYear = t.EffectiveFromSchoolYear, EffectiveToSchoolYear = t.EffectiveToSchoolYear,
            SourceDocumentName = t.SourceDocumentName, SourceDocumentNumber = t.SourceDocumentNumber, SourceDocumentDate = t.SourceDocumentDate,
            SourceAnnex = t.SourceAnnex, SourceUrl = t.SourceUrl, Notes = t.Notes, RowVersion = Convert.ToBase64String(t.RowVersion)
        };

        public async Task<ServiceResult<int>> CreateAsync(bool global, TemplateInput input)
        {
            var p = Permissions;
            if (global ? !p.CanManageGlobal : !p.CanManage || InstitutionId == null) return ServiceResult<int>.Forbidden();
            int? institutionId = global ? null : InstitutionId;
            return await CurriculumTx.RunAsync(_db, institutionId, async () =>
            {
                var t = new CurriculumTemplate
                {
                    InstitutionId = institutionId, VersionNumber = 1, Status = CurriculumTemplateStatus.Draft,
                    CreatedAt = DateTime.UtcNow, CreatedByUserId = _tenant.UserId
                };
                var error = await ApplyHeaderAsync(t, input, isNew: true);
                if (error != null) return ServiceResult<int>.From(error);
                using (global ? _db.BeginPlatformScope() : null)
                {
                    _db.CurriculumTemplates.Add(t);
                    await _db.SaveChangesAsync();
                }
                return ServiceResult<int>.Ok(t.Id);
            }, () => ServiceResult<int>.Fail(ServiceErrorKind.Conflict, CurriculumMessages.CodeExists, nameof(TemplateInput.Code)));
        }

        public async Task<ServiceResult> UpdateAsync(int id, TemplateInput input)
        {
            var (t, error) = await EditableAsync(id);
            if (t == null) return error!;
            return await CurriculumTx.RunAsync(_db, t.InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var current = await _db.CurriculumTemplates.Include(x => x.Grades).FirstAsync(x => x.Id == id);
                if (current.Status != CurriculumTemplateStatus.Draft) return ServiceResult.Fail(ServiceErrorKind.Conflict, CurriculumMessages.NotDraft);
                if (!string.IsNullOrEmpty(input.RowVersion)) _db.Entry(current).Property(x => x.RowVersion).OriginalValue = Convert.FromBase64String(input.RowVersion);
                var failure = await ApplyHeaderAsync(current, input, isNew: false);
                if (failure != null) return failure;
                current.UpdatedAt = DateTime.UtcNow;
                current.UpdatedByUserId = _tenant.UserId;
                current.ContentVerifiedAt = null; current.ContentVerifiedByUserId = null;
                if (current.SourceTemplateId != null && current.InstitutionId != null) current.IsModifiedFromSource = true;
                using (current.InstitutionId == null ? _db.BeginPlatformScope() : null) await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        /// <summary>Validates and copies the header; the grades are synchronized (hours of a removed grade are removed).</summary>
        private async Task<ServiceResult?> ApplyHeaderAsync(CurriculumTemplate t, TemplateInput input, bool isNew)
        {
            var global = t.InstitutionId == null;
            var std = await StandardLookup.LoadAsync(_db);
            var code = CurriculumText.Code(input.Code) ?? "";
            if (code.Length == 0 || code.Length > CurriculumLimits.TemplateCode || !CurriculumText.ValidCode(code))
                return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.CodeInvalid, nameof(TemplateInput.Code));
            var name = CurriculumText.Trim(input.Name);
            if (name == null) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.NameRequired, nameof(TemplateInput.Name));
            if (isNew || !string.Equals(t.Code, code, StringComparison.Ordinal))
            {
                // The code names the family: it can change only on the first version, while nobody refers to it.
                if (!isNew && (t.VersionNumber > 1 || await _db.CurriculumTemplates.IgnoreQueryFilters().AnyAsync(x => x.SourceTemplateId == t.Id)))
                    return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.CodeExists, nameof(TemplateInput.Code));
                if (await _db.CurriculumTemplates.AnyAsync(x => x.InstitutionId == t.InstitutionId && x.Code == code && x.Id != t.Id))
                    return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.CodeExists, nameof(TemplateInput.Code));
            }

            byte cycleFrom, cycleTo;
            if (global)
            {
                var cycle = std.Find(StandardKind.Cycle, input.CycleCode);
                if (cycle == null) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.CycleRequired, nameof(TemplateInput.CycleCode));
                var track = std.Find(StandardKind.Track, input.TrackCode);
                var profile = std.Find(StandardKind.Profile, input.ProfileCode);
                var spec = std.Find(StandardKind.Specialization, input.SpecializationCode);
                if (!string.IsNullOrWhiteSpace(input.TrackCode) && track == null) return Unknown(input.TrackCode!, StandardKind.Track, nameof(TemplateInput.TrackCode));
                if (!string.IsNullOrWhiteSpace(input.ProfileCode) && profile == null) return Unknown(input.ProfileCode!, StandardKind.Profile, nameof(TemplateInput.ProfileCode));
                if (!string.IsNullOrWhiteSpace(input.SpecializationCode) && spec == null) return Unknown(input.SpecializationCode!, StandardKind.Specialization, nameof(TemplateInput.SpecializationCode));
                // The hierarchy follows from the most specific element.
                if (spec != null) profile = std.ById[spec.ParentId!.Value];
                if (profile != null) track = std.ById[profile.ParentId!.Value];
                var regime = std.Find(StandardKind.StudyRegime, input.StudyRegimeCode);
                if (regime == null) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.RegimeRequired, nameof(TemplateInput.StudyRegimeCode));
                t.EducationCycleCode = cycle.Code;
                t.EducationTrackCode = track?.Code;
                t.ProfileCode = profile?.Code;
                t.SpecializationCode = spec?.Code;
                t.StudyRegimeCode = regime.Code;
                cycleFrom = cycle.GradeFrom ?? 0;
                cycleTo = cycle.GradeTo ?? 14;
            }
            else
            {
                var cycle = input.CycleId == null ? null : await _db.EducationCycles.AsNoTracking().FirstOrDefaultAsync(c => c.Id == input.CycleId);
                if (cycle == null) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.CycleRequired, nameof(TemplateInput.CycleId));
                var spec = input.SpecializationId == null ? null : await _db.Specializations.AsNoTracking().FirstOrDefaultAsync(s => s.Id == input.SpecializationId);
                var profileId = spec?.ProfileId ?? input.ProfileId;
                var profile = profileId == null ? null : await _db.Profiles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == profileId);
                var trackId = profile?.EducationTrackId ?? input.TrackId;
                var track = trackId == null ? null : await _db.EducationTracks.AsNoTracking().FirstOrDefaultAsync(x => x.Id == trackId);
                var regime = input.StudyRegimeId == null ? null : await _db.StudyRegimes.AsNoTracking().FirstOrDefaultAsync(x => x.Id == input.StudyRegimeId);
                if (input.SpecializationId != null && spec == null || profileId != null && profile == null || trackId != null && track == null
                    || input.StudyRegimeId != null && regime == null)
                    return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.LocalInvalid);
                t.EducationCycleId = cycle.Id;
                t.EducationTrackId = track?.Id;
                t.ProfileId = profile?.Id;
                t.SpecializationId = spec?.Id;
                t.StudyRegimeId = regime?.Id;
                // Standard codes follow from the confirmed associations (used by the eligibility of the template).
                string? StdCode(int? standardId) => standardId != null && std.ById.TryGetValue(standardId.Value, out var s) ? s.Code : null;
                t.EducationCycleCode = StdCode(cycle.StandardItemId);
                t.EducationTrackCode = StdCode(track?.StandardItemId);
                t.ProfileCode = StdCode(profile?.StandardItemId);
                t.SpecializationCode = StdCode(spec?.StandardItemId);
                t.StudyRegimeCode = StdCode(regime?.StandardItemId);
                cycleFrom = cycle.GradeFrom;
                cycleTo = cycle.GradeTo;
            }

            var form = std.Find(StandardKind.EducationForm, input.EducationFormCode);
            if (form == null) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.FormRequired, nameof(TemplateInput.EducationFormCode));
            var language = std.Find(StandardKind.TeachingLanguage, input.TeachingLanguageCode);
            if (!string.IsNullOrWhiteSpace(input.TeachingLanguageCode) && language == null)
                return Unknown(input.TeachingLanguageCode!, StandardKind.TeachingLanguage, nameof(TemplateInput.TeachingLanguageCode));

            var grades = input.Grades.Distinct().OrderBy(g => g).ToList();
            if (grades.Count == 0) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.NoGrades, nameof(TemplateInput.Grades));
            var outside = grades.FirstOrDefault(g => g < cycleFrom || g > cycleTo, (byte)255);
            if (outside != 255)
                return ServiceResult.Fail(ServiceErrorKind.Validation, new ServiceMessage(CurriculumMessages.GradeOutsideCycle, outside, cycleFrom, cycleTo), nameof(TemplateInput.Grades));
            var entry = input.EntryGradeNumber ?? cycleFrom;
            if (entry < cycleFrom || entry > cycleTo)
                return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.EntryOutsideCycle, nameof(TemplateInput.EntryGradeNumber));

            foreach (var (value, field) in new[] { (input.ApplicableFromCohortYear, nameof(TemplateInput.ApplicableFromCohortYear)),
                         (input.ApplicableToCohortYear, nameof(TemplateInput.ApplicableToCohortYear)),
                         (input.EffectiveFromSchoolYear, nameof(TemplateInput.EffectiveFromSchoolYear)),
                         (input.EffectiveToSchoolYear, nameof(TemplateInput.EffectiveToSchoolYear)) })
                if (value != null && (value < CurriculumLimits.MinYear || value > CurriculumLimits.MaxYear))
                    return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.YearInvalid, field);
            if (input.ApplicableFromCohortYear > input.ApplicableToCohortYear)
                return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.CohortsInvalid, nameof(TemplateInput.ApplicableToCohortYear));
            if (input.EffectiveFromSchoolYear > input.EffectiveToSchoolYear)
                return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.EffectiveInvalid, nameof(TemplateInput.EffectiveToSchoolYear));
            var url = CurriculumText.Trim(input.SourceUrl);
            if (url != null && !(url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
                return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.UrlInvalid, nameof(TemplateInput.SourceUrl));

            t.Code = code;
            t.Name = name;
            t.Description = CurriculumText.Trim(input.Description);
            t.EducationFormCode = form.Code;
            t.TeachingLanguageCode = language?.Code;
            t.EntryGradeNumber = entry;
            t.ApplicableFromCohortYear = input.ApplicableFromCohortYear;
            t.ApplicableToCohortYear = input.ApplicableToCohortYear;
            t.EffectiveFromSchoolYear = input.EffectiveFromSchoolYear;
            t.EffectiveToSchoolYear = input.EffectiveToSchoolYear;
            t.SourceDocumentName = CurriculumText.Trim(input.SourceDocumentName);
            t.SourceDocumentNumber = CurriculumText.Trim(input.SourceDocumentNumber);
            t.SourceDocumentDate = input.SourceDocumentDate?.Date;
            t.SourceAnnex = CurriculumText.Trim(input.SourceAnnex);
            t.SourceUrl = url;
            t.Notes = CurriculumText.Trim(input.Notes);

            // Grades: removed ones lose their hours, new ones are added.
            var removed = t.Grades.Where(g => !grades.Contains(g.GradeNumber)).ToList();
            if (removed.Count > 0)
            {
                var removedIds = removed.Select(g => g.Id).ToList();
                var hours = await _db.CurriculumTemplateItemHours.Where(h => removedIds.Contains(h.CurriculumTemplateGradeId)).ToListAsync();
                _db.CurriculumTemplateItemHours.RemoveRange(hours);
                foreach (var g in removed) t.Grades.Remove(g);
                _db.CurriculumTemplateGrades.RemoveRange(removed);
            }
            foreach (var g in grades.Where(g => t.Grades.All(x => x.GradeNumber != g)))
                t.Grades.Add(new CurriculumTemplateGrade { InstitutionId = t.InstitutionId, GradeNumber = g });
            foreach (var g in t.Grades) g.DisplayOrder = g.GradeNumber * 10;
            return null;
        }

        private static ServiceResult Unknown(string code, StandardKind kind, string field) =>
            ServiceResult.Fail(ServiceErrorKind.Validation, new ServiceMessage(CurriculumMessages.UnknownStandard, code, kind.ToString()), field);

        /// <summary>The template, if it is a draft the user may edit.</summary>
        private async Task<(CurriculumTemplate? Template, ServiceResult? Error)> EditableAsync(int id)
        {
            var t = await _db.CurriculumTemplates.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            var p = Permissions;
            if (t == null || !CanSee(t, p)) return (null, ServiceResult.NotFound());
            if (!p.CanEdit(t.InstitutionId)) return (null, ServiceResult.Forbidden());
            if (t.Status != CurriculumTemplateStatus.Draft)
                return (null, ServiceResult.Fail(ServiceErrorKind.Conflict, t.Status == CurriculumTemplateStatus.Archived ? CurriculumMessages.ArchivedReadOnly : CurriculumMessages.NotDraft));
            return (t, null);
        }

        // ------------------------------------------------------------------ items

        public async Task<ServiceResult<int>> SaveItemAsync(int templateId, int? itemId, ItemInput input)
        {
            var (t, error) = await EditableAsync(templateId);
            if (t == null) return ServiceResult<int>.From(error!);
            return await CurriculumTx.RunAsync(_db, t.InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var template = await _db.CurriculumTemplates.Include(x => x.Grades).FirstAsync(x => x.Id == templateId);
                if (template.Status != CurriculumTemplateStatus.Draft) return ServiceResult<int>.Fail(ServiceErrorKind.Conflict, CurriculumMessages.NotDraft);
                CurriculumTemplateItem item;
                if (itemId == null)
                {
                    item = new CurriculumTemplateItem
                    {
                        CurriculumTemplateId = templateId, InstitutionId = template.InstitutionId,
                        CreatedAt = DateTime.UtcNow, CreatedByUserId = _tenant.UserId,
                        // A line added with the form is a new row of the matrix.
                        RowNumber = (await _db.CurriculumTemplateItems.Where(i => i.CurriculumTemplateId == templateId).MaxAsync(i => (int?)i.RowNumber) ?? 0) + 1,
                        DisplayOrder = input.DisplayOrder ?? ((await _db.CurriculumTemplateItems.Where(i => i.CurriculumTemplateId == templateId)
                            .MaxAsync(i => (int?)i.DisplayOrder) ?? 0) + 10)
                    };
                    _db.CurriculumTemplateItems.Add(item);
                }
                else
                {
                    var found = await _db.CurriculumTemplateItems.Include(i => i.Hours).FirstOrDefaultAsync(i => i.Id == itemId && i.CurriculumTemplateId == templateId);
                    if (found == null) return ServiceResult<int>.NotFound();
                    item = found;
                    if (!string.IsNullOrEmpty(input.RowVersion)) _db.Entry(item).Property(x => x.RowVersion).OriginalValue = Convert.FromBase64String(input.RowVersion);
                    item.UpdatedAt = DateTime.UtcNow;
                    item.UpdatedByUserId = _tenant.UserId;
                    if (input.DisplayOrder != null) item.DisplayOrder = input.DisplayOrder.Value;
                }
                var failure = await ApplyItemAsync(template, item, input);
                if (failure != null) return ServiceResult<int>.From(failure);
                Touch(template);
                using (template.InstitutionId == null ? _db.BeginPlatformScope() : null) await _db.SaveChangesAsync();
                return ServiceResult<int>.Ok(item.Id);
            }, InstitutionTx.Conflict<int>);
        }

        /// <summary>An imported Draft whose content was not confirmed against the official document yet.</summary>
        public static bool NeedsConfirmation(CurriculumTemplate t) =>
            t.Status == CurriculumTemplateStatus.Draft && t.SourceContentHash != null && t.ContentVerifiedAt == null;

        private void Touch(CurriculumTemplate template)
        {
            template.UpdatedAt = DateTime.UtcNow;
            template.UpdatedByUserId = _tenant.UserId;
            template.ContentVerifiedAt = null; template.ContentVerifiedByUserId = null;
            if (template.SourceTemplateId != null && template.InstitutionId != null) template.IsModifiedFromSource = true;
        }

        private async Task<ServiceResult?> ApplyItemAsync(CurriculumTemplate template, CurriculumTemplateItem item, ItemInput input)
        {
            var global = template.InstitutionId == null;
            int? standardSubjectId = null, subjectId = null;
            if (global)
            {
                if (input.SubjectId != null) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.SubjectNotStandard, nameof(ItemInput.StandardSubjectId));
                if (input.StandardSubjectId != null)
                {
                    var s = await _db.StandardNomenclatureItems.AsNoTracking().FirstOrDefaultAsync(x => x.Id == input.StandardSubjectId && x.Kind == StandardKind.Subject);
                    if (s == null) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.SubjectNotStandard, nameof(ItemInput.StandardSubjectId));
                    standardSubjectId = s.Id;
                }
            }
            else if (input.SubjectId != null)
            {
                var s = await _db.Subjects.AsNoTracking().FirstOrDefaultAsync(x => x.Id == input.SubjectId);
                if (s == null) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.LocalInvalid, nameof(ItemInput.SubjectId));
                subjectId = s.Id;
                // Provenance: the standard subject of a takeover is kept; otherwise the confirmed association of the subject.
                standardSubjectId = item.SubjectId == s.Id && item.StandardSubjectId != null ? item.StandardSubjectId : s.StandardItemId;
            }
            var label = CurriculumText.Trim(input.Label);
            if (standardSubjectId == null && subjectId == null && label == null)
                return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.SubjectRequired, global ? nameof(ItemInput.StandardSubjectId) : nameof(ItemInput.SubjectId));
            if (input.ActivityTypeId != null)
            {
                var a = await _db.ActivityTypes.AsNoTracking().FirstOrDefaultAsync(x => x.Id == input.ActivityTypeId);
                if (a == null) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.ActivityInvalid, nameof(ItemInput.ActivityTypeId));
                if (global && a.InstitutionId != null) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.ActivityNotSystem, nameof(ItemInput.ActivityTypeId));
            }
            if (input.AreaId != null && !await _db.CurriculumAreas.AnyAsync(a => a.Id == input.AreaId)
                || input.ComponentId != null && !await _db.CurriculumComponents.AnyAsync(c => c.Id == input.ComponentId))
                return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.LocalInvalid);

            // Hours: one entry per grade of the template; an empty entry removes the hours of that grade.
            var gradeByNumber = template.Grades.ToDictionary(g => g.GradeNumber);
            var parsed = new List<(CurriculumTemplateGrade Grade, decimal? W, decimal? Min, decimal? Max, short? Annual)>();
            foreach (var h in input.Hours)
            {
                if (!gradeByNumber.TryGetValue(h.GradeNumber, out var grade)) continue;
                if (!CurriculumText.TryHours(h.Weekly, out var w) || !CurriculumText.TryHours(h.Min, out var min) || !CurriculumText.TryHours(h.Max, out var max)
                    || h.Annual is < 0 or > CurriculumLimits.MaxAnnualHours
                    || min != null && max != null && min > max || w != null && (min != null && w < min || max != null && w > max))
                    return ServiceResult.Fail(ServiceErrorKind.Validation, new ServiceMessage(CurriculumMessages.HoursInvalid, GradeLabel(h.GradeNumber)), "Hours");
                parsed.Add((grade, w, min, max, h.Annual));
            }

            item.StandardSubjectId = standardSubjectId;
            item.SubjectId = subjectId;
            item.Label = label;
            item.ActivityTypeId = input.ActivityTypeId;
            item.CurriculumAreaId = input.AreaId;
            item.CurriculumComponentId = input.ComponentId;
            item.Requirement = input.Requirement == CurriculumRequirement.Optional ? CurriculumRequirement.Optional : CurriculumRequirement.Mandatory;
            item.Notes = CurriculumText.Trim(input.Notes);

            foreach (var (grade, w, min, max, annual) in parsed)
            {
                var existing = item.Hours.FirstOrDefault(x => x.CurriculumTemplateGradeId == grade.Id && grade.Id != 0);
                var empty = w == null && min == null && max == null && annual == null;
                if (empty)
                {
                    if (existing != null) { item.Hours.Remove(existing); _db.CurriculumTemplateItemHours.Remove(existing); }
                    continue;
                }
                if (existing == null)
                {
                    existing = new CurriculumTemplateItemHours { CurriculumTemplateId = template.Id, InstitutionId = template.InstitutionId, Grade = grade };
                    item.Hours.Add(existing);
                }
                existing.WeeklyHours = w;
                existing.MinWeeklyHours = min;
                existing.MaxWeeklyHours = max;
                existing.AnnualHours = annual;
                existing.ValueKind = KindOf(w, min, max, annual);
                existing.IsNotApplicable = false;
            }
            return null;
        }

        public static string GradeLabel(byte grade) => Models.Structure.GradeNames.ShortName(grade);

        public async Task<ServiceResult> DeleteItemAsync(int itemId)
        {
            var item = await _db.CurriculumTemplateItems.AsNoTracking().FirstOrDefaultAsync(i => i.Id == itemId);
            if (item == null) return ServiceResult.NotFound();
            var (t, error) = await EditableAsync(item.CurriculumTemplateId);
            if (t == null) return error!;
            return await CurriculumTx.RunAsync(_db, t.InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var template = await _db.CurriculumTemplates.FirstAsync(x => x.Id == t.Id);
                if (template.Status != CurriculumTemplateStatus.Draft) return ServiceResult.Fail(ServiceErrorKind.Conflict, CurriculumMessages.NotDraft);
                var current = await _db.CurriculumTemplateItems.FirstOrDefaultAsync(i => i.Id == itemId);
                if (current == null) return ServiceResult.NotFound();
                _db.CurriculumTemplateItems.Remove(current);
                Touch(template);
                using (template.InstitutionId == null ? _db.BeginPlatformScope() : null) await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        // ------------------------------------------------------------------ lifecycle

        /// <summary>
        /// Problems that prevent publishing: no grade, no line, a line without hours, a grade without hours, unknown or
        /// inactive standard codes (global templates), an inconsistent hierarchy, invalid intervals.
        /// </summary>
        internal static IReadOnlyList<ServiceMessage> Validate(CurriculumTemplate t, StandardLookup std, IReadOnlyList<ActivityType>? _)
        {
            var problems = new List<ServiceMessage>();
            if (t.Grades.Count == 0) problems.Add(new ServiceMessage(CurriculumMessages.NoGrades));
            if (t.Items.Count == 0) problems.Add(new ServiceMessage(CurriculumMessages.NoItems));
            var gradeIds = t.Grades.Select(g => g.Id).ToHashSet();
            foreach (var i in t.Items.Where(i => !i.Hours.Any(h => gradeIds.Contains(h.CurriculumTemplateGradeId))))
                problems.Add(new ServiceMessage(CurriculumMessages.ItemWithoutHours, i.Subject?.Name ?? i.StandardSubject?.Name ?? i.Label ?? "?"));
            if (t.Items.Count > 0)
                foreach (var g in t.Grades.Where(g => !t.Items.Any(i => i.Hours.Any(h => h.CurriculumTemplateGradeId == g.Id))))
                    problems.Add(new ServiceMessage(CurriculumMessages.GradeWithoutHours, GradeLabel(g.GradeNumber)));
            if (t.InstitutionId == null)
            {
                void Check(StandardKind kind, string? code, bool required)
                {
                    if (string.IsNullOrWhiteSpace(code))
                    {
                        if (required) problems.Add(new ServiceMessage(kind == StandardKind.Cycle ? CurriculumMessages.CycleRequired : CurriculumMessages.RegimeRequired));
                        return;
                    }
                    var item = std.Find(kind, code);
                    if (item == null) problems.Add(new ServiceMessage(CurriculumMessages.UnknownStandard, code, kind.ToString()));
                    else if (!item.IsActive) problems.Add(new ServiceMessage(CurriculumMessages.InactiveStandard, item.Name));
                }
                Check(StandardKind.Cycle, t.EducationCycleCode, true);
                Check(StandardKind.Track, t.EducationTrackCode, false);
                Check(StandardKind.Profile, t.ProfileCode, false);
                Check(StandardKind.Specialization, t.SpecializationCode, false);
                Check(StandardKind.StudyRegime, t.StudyRegimeCode, true);
                Check(StandardKind.EducationForm, t.EducationFormCode, false);
                Check(StandardKind.TeachingLanguage, t.TeachingLanguageCode, false);
                var spec = std.Find(StandardKind.Specialization, t.SpecializationCode);
                var profile = std.Find(StandardKind.Profile, t.ProfileCode);
                if (spec != null && (profile == null || spec.ParentId != profile.Id))
                    problems.Add(new ServiceMessage(CurriculumMessages.SpecWithoutProfile, std.ById[spec.ParentId!.Value].Name));
                var track = std.Find(StandardKind.Track, t.EducationTrackCode);
                if (profile != null && (track == null || profile.ParentId != track.Id))
                    problems.Add(new ServiceMessage(CurriculumMessages.ProfileWithoutTrack, std.ById[profile.ParentId!.Value].Name));
                foreach (var i in t.Items.Where(i => i.StandardSubject != null && !i.StandardSubject.IsActive))
                    problems.Add(new ServiceMessage(CurriculumMessages.InactiveStandard, i.StandardSubject!.Name));
                foreach (var i in t.Items.Where(i => i.SubjectId != null))
                    problems.Add(new ServiceMessage(CurriculumMessages.SubjectNotStandard));
            }
            else if (t.EducationCycleId == null) problems.Add(new ServiceMessage(CurriculumMessages.CycleRequired));
            if (t.ApplicableFromCohortYear > t.ApplicableToCohortYear) problems.Add(new ServiceMessage(CurriculumMessages.CohortsInvalid));
            if (t.EffectiveFromSchoolYear > t.EffectiveToSchoolYear) problems.Add(new ServiceMessage(CurriculumMessages.EffectiveInvalid));
            return problems;
        }

        private async Task<CurriculumTemplate?> LoadFullAsync(int id, bool tracking) =>
            await (tracking ? _db.CurriculumTemplates : _db.CurriculumTemplates.AsNoTracking())
                .Include(x => x.Grades)
                .Include(x => x.Areas)
                .Include(x => x.Components)
                .Include(x => x.ReferenceTotals)
                .Include(x => x.Items).ThenInclude(i => i.Hours).ThenInclude(h => h.Activities)
                .Include(x => x.Items).ThenInclude(i => i.StandardSubject)
                .Include(x => x.Items).ThenInclude(i => i.Subject)
                .AsSplitQuery()
                .FirstOrDefaultAsync(x => x.Id == id);

        public async Task<IReadOnlyList<ServiceMessage>> CheckPublishAsync(int id)
        {
            var t = await LoadFullAsync(id, false);
            if (t == null) return Array.Empty<ServiceMessage>();
            return Validate(t, await StandardLookup.LoadAsync(_db), null);
        }

        public async Task<ServiceResult> PublishAsync(int id, bool markOfficial = false)
        {
            var t = await _db.CurriculumTemplates.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            var p = Permissions;
            if (t == null || !CanSee(t, p)) return ServiceResult.NotFound();
            if (!p.CanPublishScope(t.InstitutionId)) return ServiceResult.Forbidden();
            return await CurriculumTx.RunAsync(_db, t.InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var current = await LoadFullAsync(id, true);
                if (current!.Status != CurriculumTemplateStatus.Draft) return ServiceResult.Fail(ServiceErrorKind.Conflict, CurriculumMessages.NotDraft);
                // A template imported from the predefined plans is published only after its content was confirmed.
                if (NeedsConfirmation(current)) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumSeedMessages.ConfirmRequired);
                if (markOfficial)
                {
                    if (current.InstitutionId != null) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.NotGlobal);
                    if (string.IsNullOrWhiteSpace(current.SourceDocumentName) || string.IsNullOrWhiteSpace(current.SourceDocumentNumber) && current.SourceDocumentDate == null)
                        return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.OfficialNeedsSource);
                }
                var problems = Validate(current, await StandardLookup.LoadAsync(_db), null);
                if (problems.Count > 0) return ServiceResult.Fail(ServiceErrorKind.Validation, problems[0], null, problems.Skip(1).ToList());
                // The errors of the plan check (values, distribution on activities, associations…) also block publishing.
                if (_validation != null)
                {
                    var check = await _validation.CheckAsync(id);
                    var errors = check.Value?.Issues.Where(i => i.Severity == IssueSeverity.Error).Select(i => new ServiceMessage(i.Key, i.Args)).ToList()
                                 ?? new List<ServiceMessage>();
                    if (errors.Count > 0) return ServiceResult.Fail(ServiceErrorKind.Validation, errors[0], null, errors.Skip(1).ToList());
                }
                current.Status = CurriculumTemplateStatus.Published;
                if (markOfficial) current.IsOfficial = true;
                current.PublishedAt = DateTime.UtcNow;
                current.PublishedByUserId = _tenant.UserId;
                current.UpdatedAt = current.PublishedAt;
                current.UpdatedByUserId = _tenant.UserId;
                using (current.InstitutionId == null ? _db.BeginPlatformScope() : null) await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        /// <summary>Archives a published version: copies and the plans already made from it are not affected.</summary>
        public async Task<ServiceResult> ArchiveAsync(int id) => await ChangeAsync(id, requireEdit: true, t =>
        {
            if (t.Status != CurriculumTemplateStatus.Published) return ServiceResult.Fail(ServiceErrorKind.Conflict, CurriculumMessages.NotPublished);
            t.Status = CurriculumTemplateStatus.Archived;
            t.ArchivedAt = DateTime.UtcNow;
            return null;
        });

        public async Task<ServiceResult> SetOfficialAsync(int id, bool official)
        {
            if (!Permissions.CanManageGlobal) return ServiceResult.Forbidden();
            return await ChangeAsync(id, requireEdit: true, t =>
            {
                if (t.InstitutionId != null) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.NotGlobal);
                if (t.Status == CurriculumTemplateStatus.Archived) return ServiceResult.Fail(ServiceErrorKind.Conflict, CurriculumMessages.ArchivedReadOnly);
                if (official && (string.IsNullOrWhiteSpace(t.SourceDocumentName) || string.IsNullOrWhiteSpace(t.SourceDocumentNumber) && t.SourceDocumentDate == null))
                    return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.OfficialNeedsSource);
                if (official && NeedsConfirmation(t)) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumSeedMessages.ConfirmRequired);
                t.IsOfficial = official;
                return null;
            });
        }

        /// <summary>
        /// The only change allowed on a published version: setting (or bringing earlier) the end of its applicability, e.g.
        /// when a new framework replaces it for the next generations. The content stays unchanged.
        /// </summary>
        public async Task<ServiceResult> CloseApplicabilityAsync(int id, CloseApplicabilityInput input) => await ChangeAsync(id, requireEdit: true, t =>
        {
            if (t.Status != CurriculumTemplateStatus.Published) return ServiceResult.Fail(ServiceErrorKind.Conflict, CurriculumMessages.NotPublished);
            bool Narrows(short? value, short? current, short? from) =>
                value == null ? current == null : value >= CurriculumLimits.MinYear && value <= CurriculumLimits.MaxYear
                                                  && (current == null || value <= current) && (from == null || value >= from);
            if (!Narrows(input.ApplicableToCohortYear, t.ApplicableToCohortYear, t.ApplicableFromCohortYear)
                || !Narrows(input.EffectiveToSchoolYear, t.EffectiveToSchoolYear, t.EffectiveFromSchoolYear))
                return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.CloseOnlyNarrows);
            t.ApplicableToCohortYear = input.ApplicableToCohortYear;
            t.EffectiveToSchoolYear = input.EffectiveToSchoolYear;
            return null;
        });

        private async Task<ServiceResult> ChangeAsync(int id, bool requireEdit, Func<CurriculumTemplate, ServiceResult?> change)
        {
            var t = await _db.CurriculumTemplates.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            var p = Permissions;
            if (t == null || !CanSee(t, p)) return ServiceResult.NotFound();
            if (requireEdit && !p.CanEdit(t.InstitutionId)) return ServiceResult.Forbidden();
            return await CurriculumTx.RunAsync(_db, t.InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var current = await _db.CurriculumTemplates.FirstAsync(x => x.Id == id);
                var failure = change(current);
                if (failure != null) return failure;
                current.UpdatedAt = DateTime.UtcNow;
                current.UpdatedByUserId = _tenant.UserId;
                using (current.InstitutionId == null ? _db.BeginPlatformScope() : null) await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }

        /// <summary>New Draft version of a family: a copy of the latest version (header and content), linked to it.</summary>
        public async Task<ServiceResult<int>> NewVersionAsync(int id)
        {
            var t = await _db.CurriculumTemplates.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            var p = Permissions;
            if (t == null || !CanSee(t, p)) return ServiceResult<int>.NotFound();
            if (!p.CanEdit(t.InstitutionId)) return ServiceResult<int>.Forbidden();
            return await CurriculumTx.RunAsync(_db, t.InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var source = await LoadFullAsync(id, false);
                var family = await _db.CurriculumTemplates.AsNoTracking().Where(x => x.InstitutionId == source!.InstitutionId && x.Code == source.Code)
                    .Select(x => new { x.Id, x.VersionNumber, x.Status }).ToListAsync();
                var draft = family.FirstOrDefault(x => x.Status == CurriculumTemplateStatus.Draft);
                if (draft != null) return ServiceResult<int>.Fail(ServiceErrorKind.Conflict, new ServiceMessage(CurriculumMessages.DraftExists, $"v{draft.VersionNumber}"));
                if (family.Any(x => x.VersionNumber > source!.VersionNumber)) return ServiceResult<int>.Fail(ServiceErrorKind.Conflict, CurriculumMessages.NewerVersionExists);
                var copy = Copy(source!, source!.InstitutionId, source.Code, source.Name, null);
                copy.VersionNumber = family.Max(x => x.VersionNumber) + 1;
                copy.PreviousVersionId = source.Id;
                copy.SourceTemplateId = source.SourceTemplateId;
                copy.IsOfficial = false;
                copy.IsModifiedFromSource = source.IsModifiedFromSource;
                copy.SourceDocumentName = source.SourceDocumentName;
                copy.SourceDocumentNumber = source.SourceDocumentNumber;
                copy.SourceDocumentDate = source.SourceDocumentDate;
                copy.SourceAnnex = source.SourceAnnex;
                copy.SourceUrl = source.SourceUrl;
                using (copy.InstitutionId == null ? _db.BeginPlatformScope() : null)
                {
                    _db.CurriculumTemplates.Add(copy);
                    await _db.SaveChangesAsync();
                }
                return ServiceResult<int>.Ok(copy.Id);
            }, InstitutionTx.Conflict<int>);
        }

        /// <summary>Independent copy in the same scope (a new family, version 1, Draft), with grades, lines and hours.</summary>
        public async Task<ServiceResult<int>> DuplicateAsync(int id, DuplicateInput input)
        {
            var t = await _db.CurriculumTemplates.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            var p = Permissions;
            if (t == null || !CanSee(t, p)) return ServiceResult<int>.NotFound();
            if (!p.CanEdit(t.InstitutionId)) return ServiceResult<int>.Forbidden();
            var code = CurriculumText.Code(input.Code) ?? "";
            if (code.Length == 0 || code.Length > CurriculumLimits.TemplateCode || !CurriculumText.ValidCode(code))
                return ServiceResult<int>.Fail(ServiceErrorKind.Validation, CurriculumMessages.CodeInvalid, nameof(DuplicateInput.Code));
            var name = CurriculumText.Trim(input.Name);
            if (name == null || name.Length > CurriculumLimits.TemplateName)
                return ServiceResult<int>.Fail(ServiceErrorKind.Validation, CurriculumMessages.NameRequired, nameof(DuplicateInput.Name));
            return await CurriculumTx.RunAsync(_db, t.InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                if (await _db.CurriculumTemplates.AnyAsync(x => x.InstitutionId == t.InstitutionId && x.Code == code))
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, CurriculumMessages.CodeExists, nameof(DuplicateInput.Code));
                var source = await LoadFullAsync(id, false);
                var copy = Copy(source!, source!.InstitutionId, code, name, null);
                copy.SourceTemplateId = source.Id;
                using (copy.InstitutionId == null ? _db.BeginPlatformScope() : null)
                {
                    _db.CurriculumTemplates.Add(copy);
                    await _db.SaveChangesAsync();
                }
                return ServiceResult<int>.Ok(copy.Id);
            }, () => ServiceResult<int>.Fail(ServiceErrorKind.Validation, CurriculumMessages.CodeExists, nameof(DuplicateInput.Code)));
        }

        /// <summary>
        /// Deep copy (new rows, nothing shared with the source). Grades limited to <paramref name="grades"/> when given;
        /// lines without hours on the kept grades are left out. Subjects of the lines are mapped by <paramref name="subjectMap"/>
        /// (standard id → own subject id) when copying a global template into an institution.
        /// </summary>
        internal CurriculumTemplate Copy(CurriculumTemplate source, int? institutionId, string code, string name,
            IReadOnlyCollection<byte>? grades, IReadOnlyDictionary<int, int>? subjectMap = null)
        {
            var now = DateTime.UtcNow;
            var copy = new CurriculumTemplate
            {
                InstitutionId = institutionId, Code = code, Name = name, Description = source.Description, VersionNumber = 1,
                Status = CurriculumTemplateStatus.Draft,
                EducationCycleCode = source.EducationCycleCode, EducationTrackCode = source.EducationTrackCode, ProfileCode = source.ProfileCode,
                SpecializationCode = source.SpecializationCode, StudyRegimeCode = source.StudyRegimeCode, EducationFormCode = source.EducationFormCode,
                TeachingLanguageCode = source.TeachingLanguageCode, EntryGradeNumber = source.EntryGradeNumber,
                ApplicableFromCohortYear = source.ApplicableFromCohortYear, ApplicableToCohortYear = source.ApplicableToCohortYear,
                EffectiveFromSchoolYear = source.EffectiveFromSchoolYear, EffectiveToSchoolYear = source.EffectiveToSchoolYear,
                SourceDocumentName = source.SourceDocumentName, SourceDocumentNumber = source.SourceDocumentNumber,
                SourceDocumentDate = source.SourceDocumentDate, SourceAnnex = source.SourceAnnex, SourceUrl = source.SourceUrl, Notes = source.Notes,
                CreatedAt = now, CreatedByUserId = _tenant.UserId
            };
            if (institutionId != null && source.InstitutionId == institutionId)
            {
                copy.EducationCycleId = source.EducationCycleId;
                copy.EducationTrackId = source.EducationTrackId;
                copy.ProfileId = source.ProfileId;
                copy.SpecializationId = source.SpecializationId;
                copy.StudyRegimeId = source.StudyRegimeId;
            }
            var gradeMap = new Dictionary<int, CurriculumTemplateGrade>();
            foreach (var g in source.Grades.Where(g => grades == null || grades.Contains(g.GradeNumber)).OrderBy(g => g.GradeNumber))
            {
                var ng = new CurriculumTemplateGrade { InstitutionId = institutionId, GradeNumber = g.GradeNumber, DisplayOrder = g.DisplayOrder, Notes = g.Notes };
                gradeMap[g.Id] = ng;
                copy.Grades.Add(ng);
            }
            // Areas and columns of the plan, reference totals of the kept grades.
            foreach (var a in source.Areas.OrderBy(a => a.DisplayOrder))
                copy.Areas.Add(new CurriculumTemplateArea { InstitutionId = institutionId, CurriculumAreaId = a.CurriculumAreaId, DisplayOrder = a.DisplayOrder });
            foreach (var c in source.Components.OrderBy(c => c.DisplayOrder))
                copy.Components.Add(new CurriculumTemplateComponent { InstitutionId = institutionId, CurriculumComponentId = c.CurriculumComponentId, DisplayOrder = c.DisplayOrder });
            foreach (var r in source.ReferenceTotals.Where(r => gradeMap.ContainsKey(r.CurriculumTemplateGradeId)))
                copy.ReferenceTotals.Add(new CurriculumTemplateReferenceTotal
                {
                    InstitutionId = institutionId, Grade = gradeMap[r.CurriculumTemplateGradeId], CurriculumComponentId = r.CurriculumComponentId,
                    CurriculumAreaId = r.CurriculumAreaId, WeeklyHours = r.WeeklyHours, MinWeeklyHours = r.MinWeeklyHours, MaxWeeklyHours = r.MaxWeeklyHours,
                    Notes = r.Notes
                });
            // A row is copied whole when one of its lines has hours on the kept grades.
            var keptRows = source.Items.Where(i => i.Hours.Any(h => gradeMap.ContainsKey(h.CurriculumTemplateGradeId))).Select(i => i.RowNumber).ToHashSet();
            foreach (var i in source.Items.OrderBy(i => i.DisplayOrder).ThenBy(i => i.Id))
            {
                var hours = i.Hours.Where(h => gradeMap.ContainsKey(h.CurriculumTemplateGradeId)).ToList();
                if (grades != null && !keptRows.Contains(i.RowNumber)) continue;
                int? subjectId = source.InstitutionId == institutionId ? i.SubjectId
                    : i.StandardSubjectId != null && subjectMap != null && subjectMap.TryGetValue(i.StandardSubjectId.Value, out var local) ? local : null;
                var ni = new CurriculumTemplateItem
                {
                    InstitutionId = institutionId, CurriculumAreaId = i.CurriculumAreaId, CurriculumComponentId = i.CurriculumComponentId,
                    StandardSubjectId = i.StandardSubjectId, SubjectId = institutionId == null ? null : subjectId, Label = i.Label,
                    PositionCode = i.PositionCode, RowNumber = i.RowNumber, TeacherGroupCode = i.TeacherGroupCode,
                    ActivityTypeId = i.ActivityTypeId, Requirement = i.Requirement, DisplayOrder = i.DisplayOrder, Notes = i.Notes,
                    CreatedAt = now, CreatedByUserId = _tenant.UserId
                };
                foreach (var h in hours)
                {
                    var nh = new CurriculumTemplateItemHours
                    {
                        InstitutionId = institutionId, Grade = gradeMap[h.CurriculumTemplateGradeId], WeeklyHours = h.WeeklyHours,
                        MinWeeklyHours = h.MinWeeklyHours, MaxWeeklyHours = h.MaxWeeklyHours, AnnualHours = h.AnnualHours,
                        ValueKind = h.ValueKind, IsNotApplicable = h.IsNotApplicable, Requirement = h.Requirement, Notes = h.Notes, MethodNotes = h.MethodNotes
                    };
                    // The distribution on activity types belongs to the institution: copied only within it.
                    if (institutionId != null && source.InstitutionId == institutionId)
                        foreach (var a in h.Activities)
                            nh.Activities.Add(new CurriculumTemplateActivityHours { InstitutionId = institutionId, ActivityTypeId = a.ActivityTypeId, WeeklyHours = a.WeeklyHours });
                    ni.Hours.Add(nh);
                }
                copy.Items.Add(ni);
            }
            // The hours rows need the template id of the composite keys: EF sets it through the navigation of the item.
            foreach (var ni in copy.Items)
            foreach (var h in ni.Hours)
            {
                h.Item = ni;
                foreach (var a in h.Activities) a.Hours = h;
            }
            return copy;
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            var (t, error) = await EditableAsync(id);
            if (t == null) return error!;
            return await CurriculumTx.RunAsync(_db, t.InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                if (await _db.CurriculumTemplates.IgnoreQueryFilters().AnyAsync(x => x.SourceTemplateId == id || x.PreviousVersionId == id))
                    return ServiceResult.Fail(ServiceErrorKind.Conflict, CurriculumMessages.HasDependents);
                var current = await _db.CurriculumTemplates.Include(x => x.Grades).Include(x => x.Items).ThenInclude(i => i.Hours).FirstAsync(x => x.Id == id);
                if (current.Status != CurriculumTemplateStatus.Draft) return ServiceResult.Fail(ServiceErrorKind.Conflict, CurriculumMessages.NotDraft);
                _db.CurriculumTemplateItemHours.RemoveRange(current.Items.SelectMany(i => i.Hours));
                _db.CurriculumTemplateReferenceTotals.RemoveRange(await _db.CurriculumTemplateReferenceTotals.Where(r => r.CurriculumTemplateId == id).ToListAsync());
                _db.CurriculumTemplates.Remove(current);
                using (current.InstitutionId == null ? _db.BeginPlatformScope() : null) await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }
    }

    internal sealed class LocalNameMap
    {
        public Dictionary<int, string> Cycles { get; } = new();
        public Dictionary<int, string> Tracks { get; } = new();
        public Dictionary<int, string> Profiles { get; } = new();
        public Dictionary<int, string> Specializations { get; } = new();
        public Dictionary<int, string> Regimes { get; } = new();
    }
}
