using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.Curriculum;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Curriculum
{
    /// <summary>
    /// A file of global template definitions. Dataset "official" holds templates transcribed from official documents;
    /// dataset "test" holds fictitious data only: its codes must start with TEST-, it is never official and it is refused
    /// in the Production environment.
    /// </summary>
    public sealed class CatalogDefinition
    {
        public string Dataset { get; set; } = "test";
        public List<TemplateDefinition> Templates { get; set; } = new();

        public bool IsTest => !string.Equals(Dataset, "official", StringComparison.OrdinalIgnoreCase);

        private static readonly JsonSerializerOptions Options = new()
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            Converters = { new JsonStringEnumConverter() }
        };

        public static CatalogDefinition Parse(string json) =>
            JsonSerializer.Deserialize<CatalogDefinition>(json, Options) ?? new CatalogDefinition();

        public static async Task<CatalogDefinition> LoadAsync(string path) => Parse(await File.ReadAllTextAsync(path));
    }

    public sealed class TemplateDefinition
    {
        public string Code { get; set; } = string.Empty;
        public int Version { get; set; } = 1;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string Cycle { get; set; } = string.Empty;
        public string? Track { get; set; }
        public string? Profile { get; set; }
        public string? Specialization { get; set; }
        public string Regime { get; set; } = "NORMAL";
        public string Form { get; set; } = "ZI";
        public string? Language { get; set; }
        public byte EntryGrade { get; set; }
        public List<byte> Grades { get; set; } = new();
        public short? ApplicableFromCohort { get; set; }
        public short? ApplicableToCohort { get; set; }
        public short? EffectiveFrom { get; set; }
        public short? EffectiveTo { get; set; }
        public SourceDefinition? Source { get; set; }
        public string? Notes { get; set; }
        public bool IsOfficial { get; set; }
        public bool Publish { get; set; } = true;
        public List<ItemDefinition> Items { get; set; } = new();
    }

    public sealed class SourceDefinition
    {
        public string? Name { get; set; }
        public string? Number { get; set; }
        public DateTime? Date { get; set; }
        public string? Annex { get; set; }
        public string? Url { get; set; }
    }

    public sealed class ItemDefinition
    {
        public string? Area { get; set; }
        public string? Component { get; set; }
        /// <summary>Standard subject code; or Label for a line without subject.</summary>
        public string? Subject { get; set; }
        public string? Label { get; set; }
        /// <summary>System activity type code, only when the document states it.</summary>
        public string? Activity { get; set; }
        public CurriculumRequirement Requirement { get; set; } = CurriculumRequirement.Mandatory;
        public int? Order { get; set; }
        public string? Notes { get; set; }
        /// <summary>Hours per grade number ("9", "10"…).</summary>
        public Dictionary<string, HoursDefinition> Hours { get; set; } = new();
    }

    public sealed class HoursDefinition
    {
        public decimal? Weekly { get; set; }
        public decimal? Min { get; set; }
        public decimal? Max { get; set; }
        public short? Annual { get; set; }
    }

    public enum ImportOutcome
    {
        Created,
        Updated,
        Unchanged,
        Conflict,
        Invalid
    }

    public sealed record ImportResult(string Code, int Version, ImportOutcome Outcome, IReadOnlyList<string> Messages);

    public interface ICurriculumCatalogImporter
    {
        /// <summary>
        /// Idempotent import of global templates, keyed by (Code, Version): a missing version is created (and published if asked),
        /// a Draft is replaced by the definition, a published or archived version is left untouched (Unchanged when it matches
        /// the definition, Conflict otherwise: a change needs a new version). Each template is imported in its own transaction.
        /// Infrastructure only (command line, tests): no page calls it.
        /// </summary>
        Task<IReadOnlyList<ImportResult>> ImportAsync(CatalogDefinition definition, bool allowTestData);
    }

    public class CurriculumCatalogImporter : ICurriculumCatalogImporter
    {
        public const string TestPrefix = "TEST-";
        private readonly ApplicationDbContext _db;

        public CurriculumCatalogImporter(ApplicationDbContext db) => _db = db;

        public async Task<IReadOnlyList<ImportResult>> ImportAsync(CatalogDefinition definition, bool allowTestData)
        {
            var results = new List<ImportResult>();
            if (definition.IsTest && !allowTestData)
            {
                results.Add(new ImportResult("*", 0, ImportOutcome.Invalid, new[] { "Test data is not allowed in this environment." }));
                return results;
            }
            foreach (var d in definition.Templates.OrderBy(d => d.Code).ThenBy(d => d.Version))
            {
                _db.ChangeTracker.Clear();
                results.Add(await ImportOneAsync(d, definition.IsTest));
            }
            _db.ChangeTracker.Clear();
            return results;
        }

        private async Task<ImportResult> ImportOneAsync(TemplateDefinition d, bool test)
        {
            var code = CurriculumText.Code(d.Code) ?? "";
            var errors = new List<string>();
            if (test && !code.StartsWith(TestPrefix, StringComparison.Ordinal)) errors.Add($"Test templates must use codes starting with {TestPrefix}.");
            if (test && d.IsOfficial) errors.Add("Test templates cannot be official.");
            if (d.IsOfficial && (string.IsNullOrWhiteSpace(d.Source?.Name) || string.IsNullOrWhiteSpace(d.Source?.Number) && d.Source?.Date == null))
                errors.Add("An official template needs its source document (name and number or date).");
            var std = await StandardLookup.LoadAsync(_db);
            var activities = await _db.ActivityTypes.AsNoTracking().Where(a => a.InstitutionId == null).ToDictionaryAsync(a => a.Code.ToUpperInvariant());
            var components = await _db.CurriculumComponents.AsNoTracking().ToDictionaryAsync(c => c.Code.ToUpperInvariant());
            var areas = await _db.CurriculumAreas.AsNoTracking().ToDictionaryAsync(c => c.Code.ToUpperInvariant());
            void Need(StandardKind kind, string? value, bool required)
            {
                if (string.IsNullOrWhiteSpace(value)) { if (required) errors.Add($"Missing {kind}."); return; }
                if (std.Find(kind, value) == null) errors.Add($"Unknown {kind} code {value}.");
            }
            Need(StandardKind.Cycle, d.Cycle, true);
            Need(StandardKind.Track, d.Track, false);
            Need(StandardKind.Profile, d.Profile, false);
            Need(StandardKind.Specialization, d.Specialization, false);
            Need(StandardKind.StudyRegime, d.Regime, true);
            Need(StandardKind.EducationForm, d.Form, true);
            Need(StandardKind.TeachingLanguage, d.Language, false);
            foreach (var i in d.Items)
            {
                if (!string.IsNullOrWhiteSpace(i.Subject) && std.Find(StandardKind.Subject, i.Subject) == null) errors.Add($"Unknown subject code {i.Subject}.");
                if (string.IsNullOrWhiteSpace(i.Subject) && string.IsNullOrWhiteSpace(i.Label)) errors.Add("A line needs a subject or a label.");
                if (!string.IsNullOrWhiteSpace(i.Activity) && !activities.ContainsKey(i.Activity.Trim().ToUpperInvariant())) errors.Add($"Unknown activity type {i.Activity}.");
                if (!string.IsNullOrWhiteSpace(i.Component) && !components.ContainsKey(i.Component.Trim().ToUpperInvariant())) errors.Add($"Unknown component {i.Component}.");
                if (!string.IsNullOrWhiteSpace(i.Area) && !areas.ContainsKey(i.Area.Trim().ToUpperInvariant())) errors.Add($"Unknown area {i.Area}.");
                foreach (var key in i.Hours.Keys)
                    if (!byte.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var g) || !d.Grades.Contains(g))
                        errors.Add($"Hours for grade {key}, which is not among the grades of the template.");
            }
            if (errors.Count > 0) return new ImportResult(code, d.Version, ImportOutcome.Invalid, errors);

            var existing = await _db.CurriculumTemplates
                .Include(t => t.Grades).Include(t => t.Items).ThenInclude(i => i.Hours)
                .AsSplitQuery()
                .FirstOrDefaultAsync(t => t.InstitutionId == null && t.Code == code && t.VersionNumber == d.Version);

            if (existing != null && existing.Status != CurriculumTemplateStatus.Draft)
            {
                var same = Fingerprint(existing, std, activities.Values.ToDictionary(a => a.Id, a => a.Code), components.Values.ToDictionary(c => c.Id, c => c.Code),
                    areas.Values.ToDictionary(a => a.Id, a => a.Code)) == Fingerprint(d, std);
                return new ImportResult(code, d.Version, same ? ImportOutcome.Unchanged : ImportOutcome.Conflict,
                    same ? Array.Empty<string>() : new[] { "The published version differs from the definition: published versions never change; add a new version." });
            }

            var created = existing == null;
            using (_db.BeginPlatformScope())
            {
                await using var tx = await _db.Database.BeginTransactionAsync();
                var t = existing ?? new CurriculumTemplate { InstitutionId = null, Code = code, VersionNumber = d.Version, CreatedAt = DateTime.UtcNow };
                if (created)
                {
                    var previous = await _db.CurriculumTemplates.AsNoTracking()
                        .Where(x => x.InstitutionId == null && x.Code == code && x.VersionNumber < d.Version)
                        .OrderByDescending(x => x.VersionNumber).Select(x => new { x.Id }).FirstOrDefaultAsync();
                    if (previous != null && !await _db.CurriculumTemplates.AnyAsync(x => x.PreviousVersionId == previous.Id)) t.PreviousVersionId = previous.Id;
                    _db.CurriculumTemplates.Add(t);
                }
                else
                {
                    _db.CurriculumTemplateItemHours.RemoveRange(t.Items.SelectMany(i => i.Hours));
                    _db.CurriculumTemplateItems.RemoveRange(t.Items);
                    _db.CurriculumTemplateGrades.RemoveRange(t.Grades);
                    await _db.SaveChangesAsync();
                    t.Items.Clear();
                    t.Grades.Clear();
                    t.UpdatedAt = DateTime.UtcNow;
                }
                var spec = std.Find(StandardKind.Specialization, d.Specialization);
                var profile = spec != null ? std.ById[spec.ParentId!.Value] : std.Find(StandardKind.Profile, d.Profile);
                var track = profile != null ? std.ById[profile.ParentId!.Value] : std.Find(StandardKind.Track, d.Track);
                t.Name = d.Name.Trim();
                t.Description = CurriculumText.Trim(d.Description);
                t.Status = CurriculumTemplateStatus.Draft;
                t.EducationCycleCode = std.Find(StandardKind.Cycle, d.Cycle)!.Code;
                t.EducationTrackCode = track?.Code;
                t.ProfileCode = profile?.Code;
                t.SpecializationCode = spec?.Code;
                t.StudyRegimeCode = std.Find(StandardKind.StudyRegime, d.Regime)!.Code;
                t.EducationFormCode = std.Find(StandardKind.EducationForm, d.Form)!.Code;
                t.TeachingLanguageCode = std.Find(StandardKind.TeachingLanguage, d.Language)?.Code;
                t.EntryGradeNumber = d.EntryGrade;
                t.ApplicableFromCohortYear = d.ApplicableFromCohort;
                t.ApplicableToCohortYear = d.ApplicableToCohort;
                t.EffectiveFromSchoolYear = d.EffectiveFrom;
                t.EffectiveToSchoolYear = d.EffectiveTo;
                t.SourceDocumentName = CurriculumText.Trim(d.Source?.Name);
                t.SourceDocumentNumber = CurriculumText.Trim(d.Source?.Number);
                t.SourceDocumentDate = d.Source?.Date?.Date;
                t.SourceAnnex = CurriculumText.Trim(d.Source?.Annex);
                t.SourceUrl = CurriculumText.Trim(d.Source?.Url);
                t.Notes = CurriculumText.Trim(d.Notes);
                t.IsOfficial = !test && d.IsOfficial;
                var grades = d.Grades.Distinct().OrderBy(g => g).ToDictionary(g => g, g => new CurriculumTemplateGrade { GradeNumber = g, DisplayOrder = g * 10 });
                foreach (var g in grades.Values) t.Grades.Add(g);
                var order = 0;
                foreach (var i in d.Items)
                {
                    order += 10;
                    var item = new CurriculumTemplateItem
                    {
                        // Each line of a definition is a row of the matrix.
                        RowNumber = order / 10,
                        StandardSubjectId = std.Find(StandardKind.Subject, i.Subject)?.Id, Label = CurriculumText.Trim(i.Label),
                        ActivityTypeId = string.IsNullOrWhiteSpace(i.Activity) ? null : activities[i.Activity.Trim().ToUpperInvariant()].Id,
                        CurriculumComponentId = string.IsNullOrWhiteSpace(i.Component) ? null : components[i.Component.Trim().ToUpperInvariant()].Id,
                        CurriculumAreaId = string.IsNullOrWhiteSpace(i.Area) ? null : areas[i.Area.Trim().ToUpperInvariant()].Id,
                        Requirement = i.Requirement, DisplayOrder = i.Order ?? order, Notes = CurriculumText.Trim(i.Notes), CreatedAt = DateTime.UtcNow
                    };
                    foreach (var (key, h) in i.Hours)
                        item.Hours.Add(new CurriculumTemplateItemHours
                        {
                            Grade = grades[byte.Parse(key, CultureInfo.InvariantCulture)], Item = item,
                            WeeklyHours = h.Weekly, MinWeeklyHours = h.Min, MaxWeeklyHours = h.Max, AnnualHours = h.Annual,
                            ValueKind = CurriculumTemplateService.KindOf(h.Weekly, h.Min, h.Max, h.Annual)
                        });
                    t.Items.Add(item);
                }
                await _db.SaveChangesAsync();

                var messages = new List<string>();
                if (d.Publish)
                {
                    await _db.Entry(t).Collection(x => x.Items).Query().Include(i => i.StandardSubject).LoadAsync();
                    var problems = CurriculumTemplateService.Validate(t, std, null);
                    if (problems.Count > 0)
                    {
                        await tx.RollbackAsync();
                        return new ImportResult(code, d.Version, ImportOutcome.Invalid, problems.Select(p => p.Key + (p.Args.Length > 0 ? " " + string.Join(", ", p.Args) : "")).ToList());
                    }
                    t.Status = CurriculumTemplateStatus.Published;
                    t.PublishedAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync();
                    messages.Add("Published.");
                }
                await tx.CommitAsync();
                return new ImportResult(code, d.Version, created ? ImportOutcome.Created : ImportOutcome.Updated, messages);
            }
        }

        private static string H(decimal? v) => v?.ToString("0.##", CultureInfo.InvariantCulture) ?? "";

        /// <summary>Canonical text of the content (header and lines) to compare a stored version with a definition.</summary>
        private static string Fingerprint(TemplateDefinition d, StandardLookup std)
        {
            var spec = std.Find(StandardKind.Specialization, d.Specialization);
            var profile = spec != null ? std.ById[spec.ParentId!.Value] : std.Find(StandardKind.Profile, d.Profile);
            var track = profile != null ? std.ById[profile.ParentId!.Value] : std.Find(StandardKind.Track, d.Track);
            var head = string.Join("|", d.Name.Trim(), std.Find(StandardKind.Cycle, d.Cycle)?.Code, track?.Code, profile?.Code, spec?.Code,
                std.Find(StandardKind.StudyRegime, d.Regime)?.Code, std.Find(StandardKind.EducationForm, d.Form)?.Code,
                std.Find(StandardKind.TeachingLanguage, d.Language)?.Code, d.EntryGrade, d.ApplicableFromCohort, d.ApplicableToCohort,
                d.EffectiveFrom, d.EffectiveTo, string.Join(",", d.Grades.Distinct().OrderBy(g => g)));
            var order = 0;
            var lines = d.Items.Select(i =>
            {
                order += 10;
                var hours = string.Join(";", i.Hours.OrderBy(h => byte.Parse(h.Key, CultureInfo.InvariantCulture))
                    .Select(h => $"{h.Key}:{H(h.Value.Weekly)}/{H(h.Value.Min)}/{H(h.Value.Max)}/{h.Value.Annual}"));
                return string.Join("|", (i.Order ?? order).ToString(CultureInfo.InvariantCulture), CurriculumText.Code(i.Subject),
                    CurriculumText.Trim(i.Label), CurriculumText.Code(i.Activity), CurriculumText.Code(i.Component), CurriculumText.Code(i.Area),
                    i.Requirement, CurriculumText.Trim(i.Notes), hours);
            }).OrderBy(x => x, StringComparer.Ordinal);
            return head + "\n" + string.Join("\n", lines);
        }

        private static string Fingerprint(CurriculumTemplate t, StandardLookup std, IReadOnlyDictionary<int, string> activities,
            IReadOnlyDictionary<int, string> components, IReadOnlyDictionary<int, string> areas)
        {
            var head = string.Join("|", t.Name, t.EducationCycleCode, t.EducationTrackCode, t.ProfileCode, t.SpecializationCode,
                t.StudyRegimeCode, t.EducationFormCode, t.TeachingLanguageCode, t.EntryGradeNumber, t.ApplicableFromCohortYear,
                t.ApplicableToCohortYear, t.EffectiveFromSchoolYear, t.EffectiveToSchoolYear,
                string.Join(",", t.Grades.Select(g => g.GradeNumber).OrderBy(g => g)));
            var grades = t.Grades.ToDictionary(g => g.Id, g => g.GradeNumber);
            var lines = t.Items.Select(i =>
            {
                var hours = string.Join(";", i.Hours.OrderBy(h => grades[h.CurriculumTemplateGradeId])
                    .Select(h => $"{grades[h.CurriculumTemplateGradeId]}:{H(h.WeeklyHours)}/{H(h.MinWeeklyHours)}/{H(h.MaxWeeklyHours)}/{h.AnnualHours}"));
                return string.Join("|", i.DisplayOrder.ToString(CultureInfo.InvariantCulture),
                    i.StandardSubjectId != null ? std.ById[i.StandardSubjectId.Value].Code : null, i.Label,
                    i.ActivityTypeId != null ? activities.GetValueOrDefault(i.ActivityTypeId.Value) : null,
                    i.CurriculumComponentId != null ? components.GetValueOrDefault(i.CurriculumComponentId.Value) : null,
                    i.CurriculumAreaId != null ? areas.GetValueOrDefault(i.CurriculumAreaId.Value) : null,
                    i.Requirement, i.Notes, hours);
            }).OrderBy(x => x, StringComparer.Ordinal);
            return head + "\n" + string.Join("\n", lines);
        }
    }
}
