using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DocumentPortal.Data.Configurations.Curriculum;
using DocumentPortal.Models.Curriculum;

namespace DocumentPortal.Services.Curriculum
{
    // ---------------------------------------------------------------------------------------------------------------
    // Predefined framework plans (Data/Seed/Curriculum/**/*.json, format "protic-curriculum-template"): one autonomous
    // file per template, with stable codes only (no database ids). The curricular data lives only in these files.
    // ---------------------------------------------------------------------------------------------------------------

    public sealed class SeedFile
    {
        public const string FormatName = "protic-curriculum-template";
        public const int SupportedFormatVersion = 1;

        public string? Format { get; set; }
        public int FormatVersion { get; set; }
        public string? Code { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public int TemplateVersion { get; set; }
        public int DataVersion { get; set; }
        /// <summary>"complete" when every value was transcribed and checked against the official document.</summary>
        public string? Completeness { get; set; }
        public SeedSource? Source { get; set; }
        public SeedClassification? Classification { get; set; }
        public SeedApplicability? Applicability { get; set; }
        public List<byte> Grades { get; set; } = new();
        public List<string> Components { get; set; } = new();
        public List<string> Areas { get; set; } = new();
        public List<SeedStandardSubject> StandardSubjects { get; set; } = new();
        public List<SeedRow> Rows { get; set; } = new();
        public SeedReferences? References { get; set; }
        public List<SeedNote> Notes { get; set; } = new();
        public SeedOptionalExamples? OptionalExamples { get; set; }
        /// <summary>State of the transcription: "verified" against the applicable official text, otherwise the open issues.</summary>
        public SeedVerification? Verification { get; set; }
        /// <summary>
        /// A plan derived from another predefined plan (e.g. an intensive regime from the standard plan): the rows of the base
        /// are taken and changed by <see cref="Changes"/>. The official reference totals are never inherited.
        /// </summary>
        public SeedExtends? Extends { get; set; }
        public SeedChanges? Changes { get; set; }

        private static readonly JsonSerializerOptions Options = new()
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        public static SeedFile Parse(string json) => JsonSerializer.Deserialize<SeedFile>(json, Options) ?? new SeedFile();
    }

    public sealed class SeedVerification
    {
        public const string Verified = "verified";
        /// <summary>"verified" or "unverified".</summary>
        public string? Status { get; set; }
        public List<string> Issues { get; set; } = new();
    }

    public sealed class SeedExtends
    {
        public string? Code { get; set; }
        /// <summary>Version of the base file the changes were written for (optional; checked when given).</summary>
        public int? TemplateVersion { get; set; }
    }

    /// <summary>Changes of a derived plan: rows removed, rows changed (same identity) or added.</summary>
    public sealed class SeedChanges
    {
        public List<SeedRowRef> RemoveRows { get; set; } = new();
        /// <summary>A row with the identity of a base row changes it (hours merged per component and grade); otherwise it is added.</summary>
        public List<SeedRow> Rows { get; set; } = new();
    }

    /// <summary>Identity of a row: its subject, or its position and label (the area narrows it when given).</summary>
    public sealed class SeedRowRef
    {
        public string? Area { get; set; }
        public string? Subject { get; set; }
        public string? Position { get; set; }
        public string? Label { get; set; }

        public bool Matches(SeedRow r) =>
            (string.IsNullOrWhiteSpace(Area) || string.Equals(Area.Trim(), r.Area?.Trim(), StringComparison.OrdinalIgnoreCase))
            && (!string.IsNullOrWhiteSpace(Subject)
                ? string.Equals(Subject.Trim(), r.Subject?.Trim(), StringComparison.OrdinalIgnoreCase)
                : !string.IsNullOrWhiteSpace(Position) && string.Equals(Position.Trim(), r.Position?.Trim(), StringComparison.OrdinalIgnoreCase)
                  && (string.IsNullOrWhiteSpace(Label) || string.Equals(Label.Trim(), r.Label?.Trim(), StringComparison.Ordinal)));

        public override string ToString() => Subject ?? $"{Position} {Label}".Trim();
    }

    public sealed class SeedSource
    {
        public string? DocumentName { get; set; }
        public string? Number { get; set; }
        public string? Date { get; set; }
        public string? Annex { get; set; }
        public string? Title { get; set; }
        public string? Url { get; set; }
        public string? PageUrl { get; set; }
        public string? Sha256 { get; set; }
        public int? Pages { get; set; }
        public string? RetrievedAt { get; set; }
        public string? Amendments { get; set; }
    }

    public sealed class SeedClassification
    {
        public string? Cycle { get; set; }
        public string? Track { get; set; }
        public string? Profile { get; set; }
        public string? Specialization { get; set; }
        public string? Form { get; set; }
        public string? Regime { get; set; }
        public string? Language { get; set; }
    }

    public sealed class SeedApplicability
    {
        public byte? EntryGrade { get; set; }
        public short? FromCohort { get; set; }
        public short? ToCohort { get; set; }
        public short? EffectiveFrom { get; set; }
        public short? EffectiveTo { get; set; }
        public string? Basis { get; set; }
    }

    public sealed class SeedStandardSubject
    {
        public string? Code { get; set; }
        public string? Name { get; set; }
        public string? ShortName { get; set; }
    }

    /// <summary>
    /// A row of the plan: a standard subject, or a generic position (LM1, LM2, BUG…) with its label. Hours per component
    /// and grade: a number (fixed, e.g. 0.5), "min-max" (interval) or "-" (does not apply).
    /// </summary>
    public sealed class SeedRow
    {
        public string? Area { get; set; }
        public string? Subject { get; set; }
        public string? Position { get; set; }
        public string? Label { get; set; }
        /// <summary>Generic name of the official table that this row concretizes (documented in the notes).</summary>
        public string? DerivedFrom { get; set; }
        public string? Notes { get; set; }
        public Dictionary<string, Dictionary<string, JsonElement>> Hours { get; set; } = new();
        /// <summary>Methodological notes of cells (component → grade → text).</summary>
        public Dictionary<string, Dictionary<string, string>>? CellNotes { get; set; }
        /// <summary>Structure of a budget row (kept in the file; summarized in the methodological notes of the cells).</summary>
        public JsonElement? Budget { get; set; }
        /// <summary>Rows with the same teacher group are normally taught by the same teacher (e.g. "INV" in primary education).</summary>
        public string? TeacherGroup { get; set; }
        /// <summary>Derived plans: a new row is inserted after this row of the base (otherwise after the last row of its area).</summary>
        public SeedRowRef? After { get; set; }
    }

    public sealed class SeedReferences
    {
        public Dictionary<string, JsonElement>? Total { get; set; }
        public Dictionary<string, Dictionary<string, JsonElement>>? Components { get; set; }
        public Dictionary<string, Dictionary<string, Dictionary<string, JsonElement>>>? Areas { get; set; }
    }

    public sealed class SeedNote
    {
        public string? Title { get; set; }
        public string? Source { get; set; }
        public string? Text { get; set; }
    }

    public sealed class SeedOptionalExamples
    {
        public string? Intro { get; set; }
        public List<SeedOptionalExample> Items { get; set; } = new();
        public string? Footnote { get; set; }
    }

    public sealed class SeedOptionalExample
    {
        public string? Title { get; set; }
        public string? Type { get; set; }
    }

    /// <summary>Messages (localization keys) of the synchronization of the predefined plans.</summary>
    public static class CurriculumSeedMessages
    {
        public const string FileUnreadable = "The file cannot be read: {0}.";
        public const string FormatUnknown = "Unknown file format: expected {0}, version {1}.";
        public const string FieldMissing = "Missing field: {0}.";
        public const string MarkedIncomplete = "The file is marked as incomplete ({0}).";
        public const string DuplicateFile = "The code {0} appears in more than one file ({1}).";
        public const string UnknownCode = "Unknown code {0} ({1}).";
        public const string GradeOutsideCycle = "Grade {0} is outside the education cycle.";
        public const string TooLong = "{0} is longer than {1} characters.";
        public const string SubjectUndeclared = "The subject {0} is neither in the standard nomenclature nor among the subjects of the file.";
        public const string SubjectInvalid = "The standard subject {0} of the file is invalid (code, name or short name).";
        public const string SubjectWillBeAdded = "The standard subject {0} ({1}) will be added to the nomenclature.";
        public const string SubjectAdded = "The standard subject {0} ({1}) was added to the nomenclature.";
        public const string SubjectNameDiffers = "The standard subject {0} is named \"{1}\" in the nomenclature and \"{2}\" in the file; the nomenclature is kept.";
        public const string RowKind = "Row {0}: give either a subject or a position with a label.";
        public const string RowUnknownArea = "{0}: the area {1} is not among the areas of the file.";
        public const string RowUnknownComponent = "{0}: the component {1} is not among the components of the file.";
        public const string RowUnknownGrade = "{0}: grade {1} is not among the grades of the file.";
        public const string RowUnknownPosition = "{0}: unknown position {1}.";
        public const string RowDuplicate = "{0} appears twice in the file.";
        public const string ValueInvalid = "{0}, {1}, grade {2}: invalid value \"{3}\".";
        public const string CellNoteWithoutCell = "{0}, {1}, grade {2}: a note is given for a cell without value.";
        public const string ReferenceInvalid = "Reference total {0}: invalid value \"{1}\".";
        public const string ReferenceMismatch = "The hours do not match the official totals: {0}";
        public const string Identical = "Identical to version v{0}.";
        public const string ImportedThenEdited = "Version v{0} was imported from this content and changed in the application afterwards; it is left unchanged.";
        public const string DraftEdited = "The draft v{0} was changed in the application after the import; it is left unchanged. Publish or delete it to import the file.";
        public const string WillCreate = "A new draft v{0} will be created.";
        public const string WillCreateVersion = "Published versions are never changed: a new draft version v{0} will be created.";
        public const string WillUpdateDraft = "The draft v{0}, unchanged since its import, will be updated.";
        public const string NewerInCatalog = "The catalog already has a newer version (v{0}) than the file (v{1}).";
        public const string Created = "Draft v{0} created.";
        public const string Updated = "Draft v{0} updated.";
        public const string NothingToDo = "Nothing to apply.";
        public const string NotFound = "No predefined plan has the code {0}.";
        public const string ConfirmRequired = "Confirm the content of the imported template (checked against the official document) before publishing it or marking it as official.";
        public const string ConfirmOnlyDraft = "Only a draft can be confirmed.";
        public const string Unverified = "Not verified: {0}";
        public const string UnverifiedGeneric = "the data of the file were not verified against the applicable official text.";
        public const string ConfirmUnverified = "The source of this template is not verified ({0}); its content cannot be confirmed. Correct the predefined plan file and synchronize again.";
        public const string BaseMissing = "The base plan {0} is not among the predefined plans.";
        public const string BaseVersion = "The changes were written for version v{1} of the base plan {0}, the file has v{2}.";
        public const string BaseCycle = "The base plans form a cycle ({0}).";
        public const string ChangeNoRow = "Change of the base plan: no row {0}.";
        public const string AnnualInvalid = "{0}, {1}, grade {2}: invalid annual value \"{3}\".";
        public const string TeacherGroupInvalid = "{0}: invalid teacher group \"{1}\".";
        public const string AbsentFromFiles = "No longer among the predefined plans; it is kept (never deleted automatically).";
    }

    /// <summary>Codes and ids the content of a template is resolved with (subjects not in the nomenclature get negative ids).</summary>
    internal sealed class SeedLookups
    {
        public StandardLookup Std { get; init; } = null!;
        public IReadOnlyDictionary<string, CurriculumComponent> Components { get; init; } = new Dictionary<string, CurriculumComponent>();
        public IReadOnlyDictionary<string, CurriculumArea> Areas { get; init; } = new Dictionary<string, CurriculumArea>();

        public IReadOnlyDictionary<int, string> ComponentCodes => Components.Values.ToDictionary(c => c.Id, c => c.Code);
        public IReadOnlyDictionary<int, string> AreaCodes => Areas.Values.ToDictionary(c => c.Id, c => c.Code);
    }

    /// <summary>The content of a file resolved against the database: header, matrix and the standard subjects to add.</summary>
    internal sealed class SeedBuild
    {
        public CurriculumTemplate Header { get; init; } = null!;
        public EditorDocument Document { get; init; } = null!;
        /// <summary>Standard subjects of the file missing from the nomenclature (temporary negative ids in the document).</summary>
        public List<StandardNomenclatureItem> MissingSubjects { get; } = new();
        /// <summary>Subject id → code, the missing subjects included.</summary>
        public Dictionary<int, string> SubjectCodes { get; } = new();
        public List<ServiceMessage> Errors { get; } = new();
        public List<ServiceMessage> Incomplete { get; } = new();
        public List<ServiceMessage> Warnings { get; } = new();
        public string Hash { get; set; } = string.Empty;
    }

    internal static class CurriculumSeed
    {
        // ------------------------------------------------------------------ values

        /// <summary>A value of the file: number (fixed), "min-max" (interval) or "-" (does not apply).</summary>
        public static bool TryValue(JsonElement e, out EditorCell cell)
        {
            cell = new EditorCell();
            if (e.ValueKind == JsonValueKind.Object)
            {
                // {"annual": n}: hours per school year (practical training, stages…), never spread over the weeks.
                if (!e.TryGetProperty("annual", out var annual) || e.EnumerateObject().Count() != 1 || annual.ValueKind != JsonValueKind.Number
                    || !annual.TryGetInt16(out var hours) || hours < 0 || hours > CurriculumLimits.MaxAnnualHours) return false;
                cell.Kind = CurriculumValueKind.Annual;
                cell.Annual = hours;
                return true;
            }
            if (e.ValueKind == JsonValueKind.Number)
            {
                if (!e.TryGetDecimal(out var d) || d < 0 || d > CurriculumLimits.MaxWeeklyHours || decimal.Round(d, 2) != d) return false;
                cell.Kind = CurriculumValueKind.Fixed;
                cell.Weekly = d;
                return true;
            }
            if (e.ValueKind != JsonValueKind.String) return false;
            var s = e.GetString()!.Trim();
            if (s == "-")
            {
                cell.NotApplicable = true;
                return true;
            }
            var dash = s.IndexOf('-', 1);
            if (dash < 0)
            {
                if (!CurriculumText.TryHours(s, out var w) || w == null) return false;
                cell.Kind = CurriculumValueKind.Fixed;
                cell.Weekly = w;
                return true;
            }
            if (!CurriculumText.TryHours(s[..dash], out var min) || !CurriculumText.TryHours(s[(dash + 1)..], out var max) || min == null || max == null || min > max)
                return false;
            cell.Kind = CurriculumValueKind.Range;
            cell.Min = min;
            cell.Max = max;
            return true;
        }

        private static bool TryReference(JsonElement e, out EditorReference reference)
        {
            reference = new EditorReference();
            if (!TryValue(e, out var c)) return false;
            if (c.NotApplicable) return false;
            reference.Weekly = c.Weekly;
            reference.Min = c.Min;
            reference.Max = c.Max;
            return true;
        }

        // ------------------------------------------------------------------ build

        /// <summary>
        /// Resolves a file against the nomenclatures: structure and codes, the matrix (rows in the order of the file, one cell per
        /// component and grade), the reference totals and the header. Problems go to Errors (validation) or Incomplete.
        /// </summary>
        public static SeedBuild Build(SeedFile f, SeedLookups lk, string fileName)
        {
            var std = lk.Std;
            var doc = new EditorDocument();
            var header = new CurriculumTemplate { InstitutionId = null, Status = CurriculumTemplateStatus.Draft };
            var b = new SeedBuild { Header = header, Document = doc };
            void Error(string key, params object[] args) => b.Errors.Add(new ServiceMessage(key, args));
            void Missing(string field) => b.Incomplete.Add(new ServiceMessage(CurriculumSeedMessages.FieldMissing, field));

            if (f.Format != SeedFile.FormatName || f.FormatVersion != SeedFile.SupportedFormatVersion)
            {
                Error(CurriculumSeedMessages.FormatUnknown, SeedFile.FormatName, SeedFile.SupportedFormatVersion);
                return b;
            }

            // Header.
            var code = CurriculumText.Code(f.Code);
            if (code == null) Missing("code");
            else if (code.Length > CurriculumLimits.TemplateCode || !CurriculumText.ValidCode(code)) Error(CurriculumMessages.CodeInvalid);
            header.Code = code ?? string.Empty;
            header.Name = CurriculumText.Trim(f.Name) ?? string.Empty;
            if (header.Name.Length == 0) Missing("name");
            header.Description = CurriculumText.Trim(f.Description);
            if (f.TemplateVersion < 1 || f.TemplateVersion > CurriculumLimits.MaxVersion) Missing("templateVersion");
            header.VersionNumber = Math.Max(1, f.TemplateVersion);
            if (!string.Equals(f.Completeness, "complete", StringComparison.OrdinalIgnoreCase))
                b.Incomplete.Add(new ServiceMessage(CurriculumSeedMessages.MarkedIncomplete, f.Completeness ?? "—"));
            // Not verified against the applicable official text: imported as a draft, but its content cannot be confirmed.
            if (f.Verification != null && !string.Equals(f.Verification.Status, SeedVerification.Verified, StringComparison.OrdinalIgnoreCase))
            {
                var issues = f.Verification.Issues.Select(CurriculumText.Trim).Where(i => i != null).Select(i => i!).ToList();
                header.SourceIssues = issues.Count == 0 ? CurriculumSeedMessages.UnverifiedGeneric : string.Join("\n", issues);
                foreach (var issue in issues.DefaultIfEmpty(null))
                    b.Warnings.Add(issue == null ? new ServiceMessage(CurriculumSeedMessages.Unverified, new ServiceMessage(CurriculumSeedMessages.UnverifiedGeneric))
                                                 : new ServiceMessage(CurriculumSeedMessages.Unverified, issue));
            }

            var s = f.Source;
            header.SourceDocumentName = CurriculumText.Trim(s?.DocumentName);
            header.SourceDocumentNumber = CurriculumText.Trim(s?.Number);
            header.SourceAnnex = CurriculumText.Trim(s?.Annex);
            header.SourceUrl = CurriculumText.Trim(s?.Url);
            if (header.SourceDocumentName == null) Missing("source.documentName");
            if (header.SourceDocumentNumber == null) Missing("source.number");
            if (header.SourceAnnex == null) Missing("source.annex");
            if (header.SourceUrl == null) Missing("source.url");
            else if (!Uri.TryCreate(header.SourceUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
                Error(CurriculumMessages.UrlInvalid);
            if (string.IsNullOrWhiteSpace(s?.Date)) Missing("source.date");
            else if (DateTime.TryParseExact(s.Date.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                header.SourceDocumentDate = date;
            else Error(CurriculumSeedMessages.UnknownCode, s.Date, "source.date");

            var c = f.Classification;
            StandardNomenclatureItem? Resolve(StandardKind kind, string? value, string field, bool required)
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    if (required) Missing(field);
                    return null;
                }
                var item = std.Find(kind, value);
                if (item == null) Error(CurriculumSeedMessages.UnknownCode, value, field);
                return item;
            }
            var cycle = Resolve(StandardKind.Cycle, c?.Cycle, "classification.cycle", true);
            header.EducationCycleCode = cycle?.Code;
            header.EducationTrackCode = Resolve(StandardKind.Track, c?.Track, "classification.track", false)?.Code;
            header.ProfileCode = Resolve(StandardKind.Profile, c?.Profile, "classification.profile", false)?.Code;
            header.SpecializationCode = Resolve(StandardKind.Specialization, c?.Specialization, "classification.specialization", false)?.Code;
            header.EducationFormCode = Resolve(StandardKind.EducationForm, c?.Form, "classification.form", true)?.Code ?? "ZI";
            header.StudyRegimeCode = Resolve(StandardKind.StudyRegime, c?.Regime, "classification.regime", true)?.Code;
            header.TeachingLanguageCode = Resolve(StandardKind.TeachingLanguage, c?.Language, "classification.language", false)?.Code;

            var a = f.Applicability;
            if (a?.EntryGrade == null) Missing("applicability.entryGrade");
            header.EntryGradeNumber = a?.EntryGrade ?? 0;
            header.ApplicableFromCohortYear = a?.FromCohort;
            header.ApplicableToCohortYear = a?.ToCohort;
            header.EffectiveFromSchoolYear = a?.EffectiveFrom;
            header.EffectiveToSchoolYear = a?.EffectiveTo;
            foreach (var y in new[] { a?.FromCohort, a?.ToCohort, a?.EffectiveFrom, a?.EffectiveTo })
                if (y != null && (y < CurriculumLimits.MinYear || y > CurriculumLimits.MaxYear)) Error(CurriculumMessages.YearInvalid);
            header.Notes = ComposeNotes(f);

            void Length(string field, string? value, int max)
            {
                if (value != null && value.Length > max) Error(CurriculumSeedMessages.TooLong, field, max);
            }
            Length("name", header.Name, CurriculumLimits.TemplateName);
            Length("description", header.Description, CurriculumLimits.TemplateDescription);
            Length("source.documentName", header.SourceDocumentName, CurriculumLimits.DocumentName);
            Length("source.number", header.SourceDocumentNumber, CurriculumLimits.DocumentNumber);
            Length("source.annex", header.SourceAnnex, CurriculumLimits.Annex);
            Length("source.url", header.SourceUrl, CurriculumLimits.Url);
            Length("notes", header.Notes, CurriculumLimits.TemplateNotes);
            Length("verification.issues", header.SourceIssues, CurriculumLimits.SourceIssues);

            // Grades, components and areas of the plan.
            if (f.Grades.Count == 0) Missing("grades");
            foreach (var g in f.Grades.Distinct())
            {
                if (cycle != null && (g < cycle.GradeFrom || g > cycle.GradeTo)) Error(CurriculumSeedMessages.GradeOutsideCycle, CurriculumTemplateService.GradeLabel(g));
                doc.Grades.Add(g);
            }
            if (cycle != null && a?.EntryGrade != null && (a.EntryGrade < cycle.GradeFrom || a.EntryGrade > cycle.GradeTo)) Error(CurriculumMessages.EntryOutsideCycle);
            var components = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (f.Components.Count == 0) Missing("components");
            foreach (var comp in f.Components.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!lk.Components.TryGetValue(comp.Trim().ToUpperInvariant(), out var entity)) { Error(CurriculumSeedMessages.UnknownCode, comp, "components"); continue; }
                components[comp.Trim()] = entity.Id;
                doc.Components.Add(entity.Id);
            }
            var areas = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var area in f.Areas.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!lk.Areas.TryGetValue(area.Trim().ToUpperInvariant(), out var entity)) { Error(CurriculumSeedMessages.UnknownCode, area, "areas"); continue; }
                areas[area.Trim()] = entity.Id;
                doc.Areas.Add(entity.Id);
            }

            // Standard subjects: reused when the code exists (the name of the nomenclature is kept), otherwise added.
            var declared = new Dictionary<string, SeedStandardSubject>(StringComparer.OrdinalIgnoreCase);
            foreach (var sub in f.StandardSubjects)
            {
                var sc = CurriculumText.Code(sub.Code);
                var name = CurriculumText.Trim(sub.Name);
                var shortName = CurriculumText.Trim(sub.ShortName);
                if (sc == null || name == null || sc.Length > CurriculumLimits.StandardCode || !CurriculumText.ValidCode(sc)
                    || name.Length > CurriculumLimits.StandardName || shortName?.Length > CurriculumLimits.StandardShortName)
                {
                    Error(CurriculumSeedMessages.SubjectInvalid, sub.Code ?? "?");
                    continue;
                }
                declared[sc] = sub;
            }
            var nextTemp = -1;
            int? SubjectId(string subjectCode)
            {
                var sc = subjectCode.Trim().ToUpperInvariant();
                var existing = std.Find(StandardKind.Subject, sc);
                if (existing != null)
                {
                    b.SubjectCodes[existing.Id] = existing.Code;
                    return existing.Id;
                }
                var added = b.MissingSubjects.FirstOrDefault(m => m.Code == sc);
                if (added != null) return added.Id;
                if (!declared.TryGetValue(sc, out var d))
                {
                    Error(CurriculumSeedMessages.SubjectUndeclared, subjectCode);
                    return null;
                }
                added = new StandardNomenclatureItem
                {
                    Id = nextTemp--, Kind = StandardKind.Subject, Code = sc, Name = d.Name!.Trim(), ShortName = CurriculumText.Trim(d.ShortName), IsActive = true
                };
                b.MissingSubjects.Add(added);
                b.SubjectCodes[added.Id] = sc;
                return added.Id;
            }
            foreach (var (sc, d) in declared)
            {
                var existing = std.Find(StandardKind.Subject, sc);
                if (existing != null && CurriculumText.NormalizeName(existing.Name) != CurriculumText.NormalizeName(d.Name))
                    b.Warnings.Add(new ServiceMessage(CurriculumSeedMessages.SubjectNameDiffers, sc, existing.Name, d.Name!.Trim()));
            }

            // Rows, in the order of the file.
            if (f.Rows.Count == 0) Missing("rows");
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < f.Rows.Count; i++)
            {
                var r = f.Rows[i];
                var subject = CurriculumText.Trim(r.Subject);
                var position = CurriculumText.Code(r.Position);
                var label = CurriculumText.Trim(r.Label);
                var rowName = subject ?? label ?? position ?? $"#{i + 1}";
                if ((subject == null) == (position == null) || position != null && label == null)
                {
                    Error(CurriculumSeedMessages.RowKind, i + 1);
                    continue;
                }
                if (position != null && !CurriculumPositions.All.Contains(position)) Error(CurriculumSeedMessages.RowUnknownPosition, rowName, position);
                Length(rowName, label, CurriculumLimits.Label);
                Length(rowName, CurriculumText.Trim(r.Notes), CurriculumLimits.ItemNotes);
                if (!seen.Add($"{r.Area}|{subject}|{position}|{label}")) Error(CurriculumSeedMessages.RowDuplicate, rowName);
                int? areaId = null;
                if (!string.IsNullOrWhiteSpace(r.Area))
                {
                    if (areas.TryGetValue(r.Area.Trim(), out var id)) areaId = id;
                    else Error(CurriculumSeedMessages.RowUnknownArea, rowName, r.Area);
                }
                var row = new EditorRow
                {
                    Key = i + 1, Order = (i + 1) * 10, AreaId = areaId, StandardSubjectId = subject != null ? SubjectId(subject) : null,
                    Label = subject != null ? null : label, PositionCode = position, Requirement = CurriculumRequirement.Mandatory,
                    Notes = CurriculumText.Trim(r.Notes), TeacherGroup = CurriculumText.Code(r.TeacherGroup)
                };
                if (row.TeacherGroup != null && (row.TeacherGroup.Length > CurriculumLimits.TeacherGroupCode || !CurriculumText.ValidCode(row.TeacherGroup)))
                    Error(CurriculumSeedMessages.TeacherGroupInvalid, rowName, r.TeacherGroup!);
                foreach (var (compCode, grades) in r.Hours)
                {
                    if (!components.TryGetValue(compCode.Trim(), out var compId)) { Error(CurriculumSeedMessages.RowUnknownComponent, rowName, compCode); continue; }
                    foreach (var (gradeKey, value) in grades)
                    {
                        if (!byte.TryParse(gradeKey, NumberStyles.None, CultureInfo.InvariantCulture, out var g) || !doc.Grades.Contains(g))
                        {
                            Error(CurriculumSeedMessages.RowUnknownGrade, rowName, gradeKey);
                            continue;
                        }
                        if (!TryValue(value, out var cell))
                        {
                            Error(value.ValueKind == JsonValueKind.Object ? CurriculumSeedMessages.AnnualInvalid : CurriculumSeedMessages.ValueInvalid,
                                rowName, compCode, gradeKey, value.ToString());
                            continue;
                        }
                        cell.ComponentId = compId;
                        cell.Grade = g;
                        row.Cells.Add(cell);
                    }
                }
                foreach (var (compCode, notes) in r.CellNotes ?? new Dictionary<string, Dictionary<string, string>>())
                foreach (var (gradeKey, text) in notes)
                {
                    var cell = components.TryGetValue(compCode.Trim(), out var compId) && byte.TryParse(gradeKey, out var g)
                        ? row.Cells.FirstOrDefault(x => x.ComponentId == compId && x.Grade == g) : null;
                    if (cell == null) { Error(CurriculumSeedMessages.CellNoteWithoutCell, rowName, compCode, gradeKey); continue; }
                    cell.MethodNotes = CurriculumText.Trim(text);
                    Length(rowName, cell.MethodNotes, CurriculumLimits.MethodNotes);
                }
                doc.Rows.Add(row);
            }

            // Official reference totals: the grade, each component of a grade, each area × component of a grade.
            void Reference(JsonElement value, byte grade, int? componentId, int? areaId, string scope)
            {
                if (!TryReference(value, out var reference)) { Error(CurriculumSeedMessages.ReferenceInvalid, scope, value.ToString()); return; }
                reference.Grade = grade;
                reference.ComponentId = componentId;
                reference.AreaId = areaId;
                doc.References.Add(reference);
            }
            bool Grade(string key, string scope, out byte g)
            {
                if (byte.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out g) && doc.Grades.Contains(g)) return true;
                Error(CurriculumSeedMessages.RowUnknownGrade, scope, key);
                return false;
            }
            var refs = f.References;
            if (refs?.Total == null || refs.Total.Count == 0) Missing("references.total");
            foreach (var (key, value) in refs?.Total ?? new Dictionary<string, JsonElement>())
                if (Grade(key, "references.total", out var g)) Reference(value, g, null, null, $"total {key}");
            foreach (var (compCode, grades) in refs?.Components ?? new Dictionary<string, Dictionary<string, JsonElement>>())
            {
                if (!components.TryGetValue(compCode.Trim(), out var compId)) { Error(CurriculumSeedMessages.RowUnknownComponent, "references.components", compCode); continue; }
                foreach (var (key, value) in grades)
                    if (Grade(key, "references.components", out var g)) Reference(value, g, compId, null, $"{compCode} {key}");
            }
            foreach (var (areaCode, byComponent) in refs?.Areas ?? new Dictionary<string, Dictionary<string, Dictionary<string, JsonElement>>>())
            {
                if (!areas.TryGetValue(areaCode.Trim(), out var areaId)) { Error(CurriculumSeedMessages.RowUnknownArea, "references.areas", areaCode); continue; }
                foreach (var (compCode, grades) in byComponent)
                {
                    if (!components.TryGetValue(compCode.Trim(), out var compId)) { Error(CurriculumSeedMessages.RowUnknownComponent, "references.areas", compCode); continue; }
                    foreach (var (key, value) in grades)
                        if (Grade(key, "references.areas", out var g)) Reference(value, g, compId, areaId, $"{areaCode} {compCode} {key}");
                }
            }

            b.Hash = Hash(header, doc, b.SubjectCodes, lk.ComponentCodes, lk.AreaCodes);
            return b;
        }

        // ------------------------------------------------------------------ derived plans

        private static SeedRow Clone(SeedRow r) => new()
        {
            Area = r.Area, Subject = r.Subject, Position = r.Position, Label = r.Label, DerivedFrom = r.DerivedFrom, Notes = r.Notes,
            Budget = r.Budget, TeacherGroup = r.TeacherGroup,
            Hours = r.Hours.ToDictionary(c => c.Key, c => new Dictionary<string, JsonElement>(c.Value), StringComparer.OrdinalIgnoreCase),
            CellNotes = r.CellNotes?.ToDictionary(c => c.Key, c => new Dictionary<string, string>(c.Value), StringComparer.OrdinalIgnoreCase)
        };

        /// <summary>
        /// The complete, independent plan of a file: the file itself, or, for a derived plan (<c>extends</c>), the rows of its base
        /// (recursively) with the changes applied. Grades, components and areas come from the derived file when given, otherwise from
        /// the base; standard subjects are merged; notes are those of the derived file when given. The official reference totals
        /// are never inherited: a derived plan states its own, taken from its document. Problems go to errors.
        /// </summary>
        public static SeedFile Materialize(SeedFile f, Func<string, SeedFile?> find, List<ServiceMessage> errors, List<ServiceMessage> incomplete)
        {
            var chain = new List<string> { CurriculumText.Code(f.Code) ?? "?" };
            return Materialize(f, find, errors, incomplete, chain);
        }

        private static SeedFile Materialize(SeedFile f, Func<string, SeedFile?> find, List<ServiceMessage> errors, List<ServiceMessage> incomplete, List<string> chain)
        {
            if (f.Extends == null) return f;
            var baseCode = CurriculumText.Code(f.Extends.Code);
            if (baseCode == null) { incomplete.Add(new ServiceMessage(CurriculumSeedMessages.FieldMissing, "extends.code")); return f; }
            if (chain.Contains(baseCode, StringComparer.OrdinalIgnoreCase) || chain.Count > 5)
            {
                errors.Add(new ServiceMessage(CurriculumSeedMessages.BaseCycle, string.Join(" → ", chain.Append(baseCode))));
                return f;
            }
            var baseFile = find(baseCode);
            if (baseFile == null) { incomplete.Add(new ServiceMessage(CurriculumSeedMessages.BaseMissing, baseCode)); return f; }
            if (f.Extends.TemplateVersion != null && f.Extends.TemplateVersion != baseFile.TemplateVersion)
                errors.Add(new ServiceMessage(CurriculumSeedMessages.BaseVersion, baseCode, f.Extends.TemplateVersion, baseFile.TemplateVersion));
            chain.Add(baseCode);
            var b = Materialize(baseFile, find, errors, incomplete, chain);

            var rows = b.Rows.Select(Clone).ToList();
            foreach (var remove in f.Changes?.RemoveRows ?? new List<SeedRowRef>())
            {
                var hit = rows.FindIndex(remove.Matches);
                if (hit < 0) errors.Add(new ServiceMessage(CurriculumSeedMessages.ChangeNoRow, remove.ToString()));
                else rows.RemoveAt(hit);
            }
            foreach (var change in f.Changes?.Rows ?? new List<SeedRow>())
            {
                var identity = new SeedRowRef { Subject = change.Subject, Position = change.Position, Label = change.Label };
                var existing = rows.FirstOrDefault(identity.Matches);
                if (existing != null)
                {
                    if (change.Area != null) existing.Area = change.Area;
                    if (change.Notes != null) existing.Notes = change.Notes;
                    if (change.DerivedFrom != null) existing.DerivedFrom = change.DerivedFrom;
                    if (change.TeacherGroup != null) existing.TeacherGroup = change.TeacherGroup;
                    if (change.Budget != null) existing.Budget = change.Budget;
                    foreach (var (comp, grades) in change.Hours)
                    {
                        if (!existing.Hours.TryGetValue(comp, out var mine)) existing.Hours[comp] = mine = new Dictionary<string, JsonElement>();
                        foreach (var (grade, value) in grades) mine[grade] = value;
                    }
                    foreach (var (comp, notes) in change.CellNotes ?? new Dictionary<string, Dictionary<string, string>>())
                    {
                        existing.CellNotes ??= new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
                        if (!existing.CellNotes.TryGetValue(comp, out var mine)) existing.CellNotes[comp] = mine = new Dictionary<string, string>();
                        foreach (var (grade, text) in notes) mine[grade] = text;
                    }
                    continue;
                }
                var added = Clone(change);
                added.After = null;
                int at;
                if (change.After != null)
                {
                    at = rows.FindIndex(change.After.Matches);
                    if (at < 0) { errors.Add(new ServiceMessage(CurriculumSeedMessages.ChangeNoRow, change.After.ToString())); at = rows.Count - 1; }
                }
                else at = rows.FindLastIndex(r => string.Equals(r.Area, change.Area, StringComparison.OrdinalIgnoreCase));
                rows.Insert(at < 0 ? rows.Count : at + 1, added);
            }

            var subjects = b.StandardSubjects.Where(x => f.StandardSubjects.All(y => !string.Equals(y.Code, x.Code, StringComparison.OrdinalIgnoreCase)))
                .Concat(f.StandardSubjects).ToList();
            var bc = b.Classification ?? new SeedClassification();
            var fc = f.Classification ?? new SeedClassification();
            var ba = b.Applicability ?? new SeedApplicability();
            var fa = f.Applicability ?? new SeedApplicability();
            return new SeedFile
            {
                Format = f.Format, FormatVersion = f.FormatVersion, Code = f.Code, Name = f.Name, Description = f.Description,
                TemplateVersion = f.TemplateVersion, DataVersion = f.DataVersion, Completeness = f.Completeness, Source = f.Source,
                Classification = new SeedClassification
                {
                    Cycle = fc.Cycle ?? bc.Cycle, Track = fc.Track ?? bc.Track, Profile = fc.Profile ?? bc.Profile,
                    Specialization = fc.Specialization ?? bc.Specialization, Form = fc.Form ?? bc.Form, Regime = fc.Regime ?? bc.Regime,
                    Language = fc.Language ?? bc.Language
                },
                Applicability = new SeedApplicability
                {
                    EntryGrade = fa.EntryGrade ?? ba.EntryGrade, FromCohort = fa.FromCohort ?? ba.FromCohort, ToCohort = fa.ToCohort ?? ba.ToCohort,
                    EffectiveFrom = fa.EffectiveFrom ?? ba.EffectiveFrom, EffectiveTo = fa.EffectiveTo ?? ba.EffectiveTo, Basis = fa.Basis ?? ba.Basis
                },
                Grades = f.Grades.Count > 0 ? f.Grades : b.Grades,
                Components = f.Components.Count > 0 ? f.Components : b.Components,
                Areas = f.Areas.Count > 0 ? f.Areas : b.Areas,
                StandardSubjects = subjects, Rows = rows,
                // Never inherited: the official totals of the derived plan come from its own document.
                References = f.References,
                Notes = f.Notes.Count > 0 ? f.Notes : b.Notes,
                OptionalExamples = f.OptionalExamples ?? b.OptionalExamples,
                Verification = f.Verification
            };
        }

        /// <summary>The notes of the template: the methodological notes of the file, then the examples of optional subjects.</summary>
        public static string? ComposeNotes(SeedFile f)
        {
            var parts = f.Notes.Where(n => !string.IsNullOrWhiteSpace(n.Text))
                .Select(n => (string.IsNullOrWhiteSpace(n.Title) ? "" : n.Title!.Trim() + (string.IsNullOrWhiteSpace(n.Source) ? "" : $" ({n.Source!.Trim()})") + "\n")
                             + n.Text!.Trim())
                .ToList();
            var ox = f.OptionalExamples;
            if (ox != null && ox.Items.Count > 0)
                parts.Add((CurriculumText.Trim(ox.Intro) is { } intro ? intro + "\n" : "")
                          + string.Join("; ", ox.Items.Select(i => string.IsNullOrWhiteSpace(i.Type) ? i.Title?.Trim() : $"{i.Title?.Trim()} ({i.Type!.Trim()})"))
                          + (CurriculumText.Trim(ox.Footnote) is { } foot ? "\n" + foot : ""));
            return parts.Count == 0 ? null : string.Join("\n\n", parts).Replace("\r\n", "\n");
        }

        // ------------------------------------------------------------------ entity

        /// <summary>Writes the header and the content of a build into a template (new, or a draft whose content was removed).</summary>
        public static void Fill(CurriculumTemplate t, SeedBuild b, IReadOnlyDictionary<int, int> subjectIds, int? userId)
        {
            var now = DateTime.UtcNow;
            var h = b.Header;
            t.InstitutionId = null;
            t.Name = h.Name;
            t.Description = h.Description;
            t.Status = CurriculumTemplateStatus.Draft;
            t.EducationCycleCode = h.EducationCycleCode;
            t.EducationTrackCode = h.EducationTrackCode;
            t.ProfileCode = h.ProfileCode;
            t.SpecializationCode = h.SpecializationCode;
            t.StudyRegimeCode = h.StudyRegimeCode;
            t.EducationFormCode = h.EducationFormCode;
            t.TeachingLanguageCode = h.TeachingLanguageCode;
            t.EntryGradeNumber = h.EntryGradeNumber;
            t.ApplicableFromCohortYear = h.ApplicableFromCohortYear;
            t.ApplicableToCohortYear = h.ApplicableToCohortYear;
            t.EffectiveFromSchoolYear = h.EffectiveFromSchoolYear;
            t.EffectiveToSchoolYear = h.EffectiveToSchoolYear;
            t.SourceDocumentName = h.SourceDocumentName;
            t.SourceDocumentNumber = h.SourceDocumentNumber;
            t.SourceDocumentDate = h.SourceDocumentDate;
            t.SourceAnnex = h.SourceAnnex;
            t.SourceUrl = h.SourceUrl;
            t.Notes = h.Notes;
            // Imported as a draft, never official nor verified: the administrator checks it against the document first.
            t.IsOfficial = false;
            t.SourceIssues = h.SourceIssues;
            t.SourceContentHash = b.Hash;
            t.ContentVerifiedAt = null;
            t.ContentVerifiedByUserId = null;

            var d = b.Document;
            var grades = new Dictionary<byte, CurriculumTemplateGrade>();
            for (var i = 0; i < d.Grades.Count; i++)
            {
                var g = new CurriculumTemplateGrade { GradeNumber = d.Grades[i], DisplayOrder = (i + 1) * 10 };
                grades[g.GradeNumber] = g;
                t.Grades.Add(g);
            }
            for (var i = 0; i < d.Components.Count; i++)
                t.Components.Add(new CurriculumTemplateComponent { CurriculumComponentId = d.Components[i], DisplayOrder = (i + 1) * 10 });
            for (var i = 0; i < d.Areas.Count; i++)
                t.Areas.Add(new CurriculumTemplateArea { CurriculumAreaId = d.Areas[i], DisplayOrder = (i + 1) * 10 });
            foreach (var r in d.References)
                t.ReferenceTotals.Add(new CurriculumTemplateReferenceTotal
                {
                    Grade = grades[r.Grade], CurriculumComponentId = r.ComponentId, CurriculumAreaId = r.AreaId,
                    WeeklyHours = r.Weekly, MinWeeklyHours = r.Min, MaxWeeklyHours = r.Max, Notes = r.Notes
                });
            foreach (var r in d.Rows)
            foreach (var compId in d.Components.Where(cid => r.Cells.Any(x => x.ComponentId == cid)))
            {
                var item = new CurriculumTemplateItem
                {
                    CurriculumAreaId = r.AreaId, CurriculumComponentId = compId,
                    StandardSubjectId = r.StandardSubjectId == null ? null : subjectIds[r.StandardSubjectId.Value],
                    Label = r.Label, PositionCode = r.PositionCode, RowNumber = r.Key, Requirement = r.Requirement,
                    DisplayOrder = r.Order, Notes = r.Notes, TeacherGroupCode = r.TeacherGroup, CreatedAt = now, CreatedByUserId = userId
                };
                foreach (var c in r.Cells.Where(x => x.ComponentId == compId).OrderBy(x => d.Grades.IndexOf(x.Grade)))
                    item.Hours.Add(new CurriculumTemplateItemHours
                    {
                        Grade = grades[c.Grade], Item = item, ValueKind = c.Kind, IsNotApplicable = c.NotApplicable,
                        WeeklyHours = c.Weekly, MinWeeklyHours = c.Min, MaxWeeklyHours = c.Max, AnnualHours = c.Annual,
                        Notes = c.Notes, MethodNotes = c.MethodNotes
                    });
                t.Items.Add(item);
            }
        }

        // ------------------------------------------------------------------ fingerprint

        private static string H(decimal? v) => v?.ToString("0.##", CultureInfo.InvariantCulture) ?? "";
        private static string T(string? v) => CurriculumText.Trim(v)?.Replace("\r\n", "\n") ?? "";

        /// <summary>
        /// Canonical text of the content of a template (header without version, status or official mark; grades, columns, areas,
        /// rows in their order, cells, reference totals), with codes instead of ids: the same for a file and for the database.
        /// </summary>
        public static string Fingerprint(CurriculumTemplate h, EditorDocument d, IReadOnlyDictionary<int, string> subjects,
            IReadOnlyDictionary<int, string> components, IReadOnlyDictionary<int, string> areas)
        {
            string S(int? id) => id == null ? "" : subjects.GetValueOrDefault(id.Value) ?? "#" + id;
            string C(int? id) => id is null or 0 ? "" : components.GetValueOrDefault(id.Value) ?? "#" + id;
            string A(int? id) => id == null ? "" : areas.GetValueOrDefault(id.Value) ?? "#" + id;
            var sb = new StringBuilder();
            void Line(params object?[] parts) => sb.Append(string.Join("|", parts.Select(p => p?.ToString() ?? ""))).Append('\n');
            Line("H", T(h.Code).ToUpperInvariant(), T(h.Name), T(h.Description), h.EducationCycleCode, h.EducationTrackCode, h.ProfileCode, h.SpecializationCode,
                h.StudyRegimeCode, h.EducationFormCode, h.TeachingLanguageCode, h.EntryGradeNumber, h.ApplicableFromCohortYear, h.ApplicableToCohortYear,
                h.EffectiveFromSchoolYear, h.EffectiveToSchoolYear);
            Line("S", T(h.SourceDocumentName), T(h.SourceDocumentNumber), h.SourceDocumentDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                T(h.SourceAnnex), T(h.SourceUrl));
            Line("N", T(h.Notes));
            // Added only when set: the fingerprint of the versions imported before these fields existed does not change.
            if (!string.IsNullOrEmpty(h.SourceIssues)) Line("V", T(h.SourceIssues));
            Line("G", string.Join(",", d.Grades));
            Line("C", string.Join(",", d.Components.Select(c => C(c))));
            Line("A", string.Join(",", d.Areas.Select(a => A(a))));
            var index = 0;
            foreach (var r in d.Rows.OrderBy(r => r.Order).ThenBy(r => r.Key))
            {
                if (string.IsNullOrEmpty(r.TeacherGroup))
                    Line("R", ++index, A(r.AreaId), S(r.StandardSubjectId), r.SubjectId, T(r.Label), r.PositionCode, r.ActivityTypeId, (int)r.Requirement, T(r.Notes));
                else
                    Line("R", ++index, A(r.AreaId), S(r.StandardSubjectId), r.SubjectId, T(r.Label), r.PositionCode, r.ActivityTypeId, (int)r.Requirement, T(r.Notes),
                        "T:" + r.TeacherGroup);
                foreach (var c in r.Cells.OrderBy(c => d.Components.IndexOf(c.ComponentId)).ThenBy(c => c.Grade))
                    Line("c", C(c.ComponentId), c.Grade, c.NotApplicable ? "NA" : ((int)c.Kind).ToString(CultureInfo.InvariantCulture),
                        c.NotApplicable ? "" : H(c.Weekly), c.NotApplicable ? "" : H(c.Min), c.NotApplicable ? "" : H(c.Max), c.NotApplicable ? null : c.Annual,
                        c.Requirement == null ? "" : ((int)c.Requirement).ToString(CultureInfo.InvariantCulture), T(c.Notes), T(c.MethodNotes),
                        string.Join(",", c.Activities.OrderBy(x => x.ActivityTypeId).Select(x => $"{x.ActivityTypeId}:{H(x.Weekly)}")));
            }
            foreach (var r in d.References.Select(r => (Line: $"F|{r.Grade}|{A(r.AreaId)}|{C(r.ComponentId)}|{H(r.Weekly)}|{H(r.Min)}|{H(r.Max)}|{T(r.Notes)}", r))
                         .OrderBy(x => x.Line, StringComparer.Ordinal))
                sb.Append(r.Line).Append('\n');
            return sb.ToString();
        }

        public static string Hash(CurriculumTemplate h, EditorDocument d, IReadOnlyDictionary<int, string> subjects,
            IReadOnlyDictionary<int, string> components, IReadOnlyDictionary<int, string> areas) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Fingerprint(h, d, subjects, components, areas)))).ToLowerInvariant();
    }
}
