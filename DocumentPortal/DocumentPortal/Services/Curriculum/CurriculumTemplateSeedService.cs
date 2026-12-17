using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Data.Configurations.Curriculum;
using DocumentPortal.Models.Curriculum;
using DocumentPortal.Services.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Curriculum
{
    /// <summary>Folder of the predefined framework plans (searched recursively for *.json).</summary>
    public sealed class CurriculumSeedOptions
    {
        public string Directory { get; set; } = string.Empty;
    }

    /// <summary>State of a predefined plan compared with the global catalog.</summary>
    public enum SeedStatus
    {
        /// <summary>No version of the family exists.</summary>
        New = 1,
        /// <summary>A version already has this content.</summary>
        Existing = 2,
        /// <summary>The file has a version number above every version of the catalog.</summary>
        NewVersionAvailable = 3,
        /// <summary>The content of the file differs from the catalog, with the same version number.</summary>
        ContentChanged = 4,
        /// <summary>Required data missing, or the file is marked incomplete.</summary>
        Incomplete = 5,
        /// <summary>Invalid structure, unknown codes, invalid values, or hours not matching the official totals.</summary>
        Invalid = 6
    }

    public enum SeedAction
    {
        None = 0,
        /// <summary>Create the first version (Draft) of the family.</summary>
        Create = 1,
        /// <summary>Create a new Draft version of the family (published versions never change).</summary>
        CreateVersion = 2,
        /// <summary>Replace the content of a Draft imported earlier and not changed since.</summary>
        UpdateDraft = 3
    }

    public sealed class SeedEntry
    {
        public string FileName { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string? Annex { get; init; }
        public string? SourceUrl { get; init; }
        public int FileVersion { get; init; }
        public int DataVersion { get; init; }
        /// <summary>Version of the catalog concerned: the identical one, or the one the action creates or updates.</summary>
        public int? CatalogVersion { get; init; }
        /// <summary>Template of the catalog concerned (identical version or the draft to update), when it exists.</summary>
        public int? TemplateId { get; init; }
        public SeedStatus Status { get; init; }
        public SeedAction Action { get; init; }
        public string Hash { get; init; } = string.Empty;
        public IReadOnlyList<ServiceMessage> Messages { get; init; } = Array.Empty<ServiceMessage>();
        public IReadOnlyList<ServiceMessage> Warnings { get; init; } = Array.Empty<ServiceMessage>();
        /// <summary>Standard subjects the action adds to the nomenclature (codes).</summary>
        public IReadOnlyList<string> SubjectsToAdd { get; init; } = Array.Empty<string>();
        public bool CanApply => Action != SeedAction.None;
    }

    public sealed class SeedApplyResult
    {
        public SeedEntry Entry { get; init; } = null!;
        public bool Applied { get; init; }
        public int? TemplateId { get; init; }
        public int? Version { get; init; }
        public IReadOnlyList<string> AddedSubjects { get; init; } = Array.Empty<string>();
        public IReadOnlyList<ServiceMessage> Messages { get; init; } = Array.Empty<ServiceMessage>();
    }

    /// <summary>Summary of a synchronization.</summary>
    public sealed class SeedReport
    {
        public int Inserted { get; set; }
        public int NewVersions { get; set; }
        public int UpdatedDrafts { get; set; }
        public int Ignored { get; set; }
        public int SubjectsAdded { get; set; }
        public int Warnings { get; set; }
        public int Errors { get; set; }
        public List<SeedApplyResult> Results { get; } = new();
    }

    /// <summary>
    /// Synchronizes the global catalog with the predefined framework plans (Data/Seed/Curriculum): a dry analysis first, then
    /// the templates chosen by the platform administrator, each in its own transaction. Idempotent: identical content is
    /// ignored, a new file creates a Draft, a changed file a new Draft version. Published versions and the copies of the
    /// institutions are never changed; nothing is published or marked official automatically. No download, no import at startup.
    /// </summary>
    public interface ICurriculumTemplateSeedService
    {
        Task<ServiceResult<IReadOnlyList<SeedEntry>>> AnalyzeAsync();
        Task<ServiceResult<SeedApplyResult>> ApplyAsync(string code);
        Task<ServiceResult<SeedReport>> ApplyAsync(IEnumerable<string> codes);
        /// <summary>Confirms that the content of a global Draft was checked against the official document.</summary>
        Task<ServiceResult> ConfirmContentAsync(int templateId, bool confirmed);
    }

    public class CurriculumTemplateSeedService : ICurriculumTemplateSeedService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;
        private readonly CurriculumSeedOptions _options;

        public CurriculumTemplateSeedService(ApplicationDbContext db, ITenantContext tenant, CurriculumSeedOptions options)
        {
            _db = db;
            _tenant = tenant;
            _options = options;
        }

        private bool Allowed => CurriculumPermissions.For(_tenant).CanManageGlobal;

        // ------------------------------------------------------------------ files

        private sealed record LoadedFile(string FileName, SeedFile? File, string? ReadError);

        private List<LoadedFile> ReadFiles()
        {
            var list = new List<LoadedFile>();
            if (string.IsNullOrEmpty(_options.Directory) || !System.IO.Directory.Exists(_options.Directory)) return list;
            foreach (var path in System.IO.Directory.EnumerateFiles(_options.Directory, "*.json", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
            {
                var name = Path.GetRelativePath(_options.Directory, path).Replace('\\', '/');
                try
                {
                    list.Add(new LoadedFile(name, SeedFile.Parse(File.ReadAllText(path)), null));
                }
                catch (Exception ex) when (ex is JsonException or IOException or NotSupportedException or InvalidOperationException)
                {
                    list.Add(new LoadedFile(name, null, ex.Message));
                }
            }
            return list;
        }

        private async Task<SeedLookups> LookupsAsync() => new()
        {
            Std = await StandardLookup.LoadAsync(_db),
            Components = await _db.CurriculumComponents.AsNoTracking().ToDictionaryAsync(c => c.Code.ToUpperInvariant()),
            Areas = await _db.CurriculumAreas.AsNoTracking().ToDictionaryAsync(a => a.Code.ToUpperInvariant())
        };

        private IQueryable<CurriculumTemplate> Family(string code) =>
            _db.CurriculumTemplates.AsNoTracking().Where(t => t.InstitutionId == null && t.Code == code)
                .Include(x => x.Grades)
                .Include(x => x.Items).ThenInclude(i => i.Hours).ThenInclude(h => h.Activities)
                .Include(x => x.Areas)
                .Include(x => x.Components)
                .Include(x => x.ReferenceTotals)
                .AsSplitQuery();

        // ------------------------------------------------------------------ analysis

        public async Task<ServiceResult<IReadOnlyList<SeedEntry>>> AnalyzeAsync()
        {
            if (!Allowed) return ServiceResult<IReadOnlyList<SeedEntry>>.Forbidden();
            var lk = await LookupsAsync();
            var files = ReadFiles();
            var codes = files.Where(f => f.File != null).GroupBy(f => CurriculumText.Code(f.File!.Code) ?? "")
                .Where(g => g.Key.Length > 0 && g.Count() > 1).ToDictionary(g => g.Key, g => string.Join(", ", g.Select(f => f.FileName)));
            var entries = new List<SeedEntry>();
            foreach (var f in files) entries.Add(await AnalyzeAsync(f, lk, codes));
            return ServiceResult<IReadOnlyList<SeedEntry>>.Ok(entries);
        }

        private async Task<SeedEntry> AnalyzeAsync(LoadedFile lf, SeedLookups lk, IReadOnlyDictionary<string, string> duplicates) =>
            (await AnalyzeFullAsync(lf, lk, duplicates)).Entry;

        private async Task<(SeedEntry Entry, SeedBuild? Build)> AnalyzeFullAsync(LoadedFile lf, SeedLookups lk, IReadOnlyDictionary<string, string> duplicates)
        {
            if (lf.File == null)
                return (new SeedEntry
                {
                    FileName = lf.FileName, Code = Path.GetFileNameWithoutExtension(lf.FileName), Name = lf.FileName, Status = SeedStatus.Invalid,
                    Messages = new[] { new ServiceMessage(CurriculumSeedMessages.FileUnreadable, lf.ReadError ?? "") }
                }, null);
            var f = lf.File;
            var b = CurriculumSeed.Build(f, lk, lf.FileName);
            var code = b.Header.Code;
            if (duplicates.TryGetValue(code, out var others)) b.Errors.Add(new ServiceMessage(CurriculumSeedMessages.DuplicateFile, code, others));

            // Structural and arithmetic check of the content, as for publishing; the official totals must match exactly.
            if (b.Errors.Count == 0 && b.Incomplete.Count == 0) Check(b, lk);

            SeedEntry Entry(SeedStatus status, SeedAction action, int? version, int? templateId, params ServiceMessage[] messages) => new()
            {
                FileName = lf.FileName, Code = code, Name = b.Header.Name.Length > 0 ? b.Header.Name : lf.FileName, Annex = b.Header.SourceAnnex,
                SourceUrl = b.Header.SourceUrl, FileVersion = f.TemplateVersion, DataVersion = f.DataVersion, CatalogVersion = version,
                TemplateId = templateId, Status = status, Action = action, Hash = b.Hash,
                Messages = messages.Concat(status == SeedStatus.Invalid ? b.Errors : status == SeedStatus.Incomplete ? b.Incomplete.Concat(b.Errors) : Enumerable.Empty<ServiceMessage>()).ToList(),
                Warnings = b.Warnings.Concat(action == SeedAction.None ? Enumerable.Empty<ServiceMessage>()
                    : b.MissingSubjects.Select(s => new ServiceMessage(CurriculumSeedMessages.SubjectWillBeAdded, s.Code, s.Name))).ToList(),
                SubjectsToAdd = action == SeedAction.None ? Array.Empty<string>() : b.MissingSubjects.Select(s => s.Code).ToList()
            };

            if (b.Incomplete.Count > 0) return (Entry(SeedStatus.Incomplete, SeedAction.None, null, null), b);
            if (b.Errors.Count > 0) return (Entry(SeedStatus.Invalid, SeedAction.None, null, null), b);

            var family = await Family(code).ToListAsync();
            if (family.Count == 0)
                return (Entry(SeedStatus.New, SeedAction.Create, f.TemplateVersion, null, new ServiceMessage(CurriculumSeedMessages.WillCreate, f.TemplateVersion)), b);

            var componentOrder = lk.Components.Values.ToDictionary(c => c.Id, c => c.DisplayOrder);
            var areaOrder = lk.Areas.Values.ToDictionary(a => a.Id, a => a.DisplayOrder);
            var subjects = lk.Std.OfKind(StandardKind.Subject).ToDictionary(s => s.Id, s => s.Code);
            foreach (var (id, sc) in b.SubjectCodes) subjects[id] = sc;
            string HashOf(CurriculumTemplate t) =>
                CurriculumSeed.Hash(t, CurriculumEditorService.ToDocument(t, componentOrder, areaOrder), subjects, lk.ComponentCodes, lk.AreaCodes);
            var versions = family.Select(t => (Template: t, Hash: HashOf(t))).OrderBy(x => x.Template.VersionNumber).ToList();

            var identical = versions.LastOrDefault(v => v.Hash == b.Hash);
            if (identical.Template != null)
                return (Entry(SeedStatus.Existing, SeedAction.None, identical.Template.VersionNumber, identical.Template.Id,
                    new ServiceMessage(CurriculumSeedMessages.Identical, identical.Template.VersionNumber)), b);
            var imported = versions.LastOrDefault(v => v.Template.SourceContentHash == b.Hash);
            if (imported.Template != null)
                return (Entry(SeedStatus.Existing, SeedAction.None, imported.Template.VersionNumber, imported.Template.Id,
                    new ServiceMessage(CurriculumSeedMessages.ImportedThenEdited, imported.Template.VersionNumber)), b);

            var max = versions.Max(v => v.Template.VersionNumber);
            var draft = versions.FirstOrDefault(v => v.Template.Status == CurriculumTemplateStatus.Draft);
            if (f.TemplateVersion > max)
            {
                if (draft.Template != null)
                    return (Entry(SeedStatus.NewVersionAvailable, SeedAction.None, draft.Template.VersionNumber, draft.Template.Id,
                        new ServiceMessage(CurriculumMessages.DraftExists, $"v{draft.Template.VersionNumber}")), b);
                return (Entry(SeedStatus.NewVersionAvailable, SeedAction.CreateVersion, f.TemplateVersion, null,
                    new ServiceMessage(CurriculumSeedMessages.WillCreateVersion, f.TemplateVersion)), b);
            }
            if (draft.Template != null)
            {
                // A draft imported earlier and not changed since is replaced; one changed in the application is kept.
                if (draft.Template.SourceContentHash != null && draft.Hash == draft.Template.SourceContentHash)
                    return (Entry(SeedStatus.ContentChanged, SeedAction.UpdateDraft, draft.Template.VersionNumber, draft.Template.Id,
                        new ServiceMessage(CurriculumSeedMessages.WillUpdateDraft, draft.Template.VersionNumber)), b);
                return (Entry(SeedStatus.ContentChanged, SeedAction.None, draft.Template.VersionNumber, draft.Template.Id,
                    new ServiceMessage(CurriculumSeedMessages.DraftEdited, draft.Template.VersionNumber)), b);
            }
            var messages = new List<ServiceMessage>();
            if (f.TemplateVersion < max) messages.Add(new ServiceMessage(CurriculumSeedMessages.NewerInCatalog, max, f.TemplateVersion));
            messages.Add(new ServiceMessage(CurriculumSeedMessages.WillCreateVersion, max + 1));
            return (Entry(SeedStatus.ContentChanged, SeedAction.CreateVersion, max + 1, null, messages.ToArray()), b);
        }

        /// <summary>The check of the editor on the content of the file: errors and differences from the official totals are errors here.</summary>
        private static void Check(SeedBuild b, SeedLookups lk)
        {
            var headerProblems = CurriculumTemplateService.Validate(b.Header, lk.Std, null)
                .Where(m => m.Key is not (CurriculumMessages.NoItems or CurriculumMessages.ItemWithoutHours or CurriculumMessages.GradeWithoutHours
                    or CurriculumMessages.NoGrades or CurriculumMessages.SubjectNotStandard))
                .ToList();
            var subjects = lk.Std.OfKind(StandardKind.Subject).ToDictionary(s => s.Id);
            foreach (var s in b.MissingSubjects) subjects[s.Id] = s;
            var context = new CurriculumValidationContext
            {
                IsGlobal = true,
                StandardSubjects = subjects,
                Components = lk.Components.Values.ToDictionary(c => c.Id),
                Areas = lk.Areas.Values.ToDictionary(a => a.Id, a => a.Name),
                HeaderProblems = headerProblems
            };
            var check = CurriculumValidationService.Check(b.Document, context);
            foreach (var issue in check.Issues)
            {
                if (issue.Key is CurriculumIssues.ReferenceIncomplete or CurriculumIssues.ReferenceExceeded)
                    b.Errors.Add(new ServiceMessage(CurriculumSeedMessages.ReferenceMismatch, new ServiceMessage(issue.Key, issue.Args)));
                else if (issue.Severity == IssueSeverity.Error) b.Errors.Add(new ServiceMessage(issue.Key, issue.Args));
                else if (issue.Severity == IssueSeverity.Warning) b.Warnings.Add(new ServiceMessage(issue.Key, issue.Args));
            }
        }

        // ------------------------------------------------------------------ apply

        public async Task<ServiceResult<SeedReport>> ApplyAsync(IEnumerable<string> codes)
        {
            if (!Allowed) return ServiceResult<SeedReport>.Forbidden();
            var report = new SeedReport();
            foreach (var code in codes.Select(c => c.Trim().ToUpperInvariant()).Distinct())
            {
                var result = await ApplyAsync(code);
                if (!result.Succeeded) return ServiceResult<SeedReport>.From(result);
                var r = result.Value!;
                report.Results.Add(r);
                if (r.Applied)
                {
                    if (r.Entry.Action == SeedAction.Create) report.Inserted++;
                    else if (r.Entry.Action == SeedAction.CreateVersion) report.NewVersions++;
                    else report.UpdatedDrafts++;
                }
                else if (r.Entry.Status is SeedStatus.Invalid or SeedStatus.Incomplete) report.Errors++;
                else report.Ignored++;
                report.SubjectsAdded += r.AddedSubjects.Count;
                report.Warnings += r.Entry.Warnings.Count(w => w.Key != CurriculumSeedMessages.SubjectWillBeAdded);
            }
            return ServiceResult<SeedReport>.Ok(report);
        }

        public async Task<ServiceResult<SeedApplyResult>> ApplyAsync(string code)
        {
            if (!Allowed) return ServiceResult<SeedApplyResult>.Forbidden();
            code = (code ?? "").Trim().ToUpperInvariant();
            var files = ReadFiles();
            var file = files.FirstOrDefault(f => f.File != null && CurriculumText.Code(f.File.Code) == code);
            if (file == null) return ServiceResult<SeedApplyResult>.Fail(ServiceErrorKind.NotFound, new ServiceMessage(CurriculumSeedMessages.NotFound, code));
            var duplicates = files.Where(f => f.File != null).GroupBy(f => CurriculumText.Code(f.File!.Code) ?? "")
                .Where(g => g.Count() > 1).ToDictionary(g => g.Key, g => string.Join(", ", g.Select(f => f.FileName)));

            SeedApplyResult? outcome = null;
            // The analysis is repeated inside the transaction of the global catalog: the decision holds for the data written.
            var tx = await CurriculumTx.RunAsync(_db, null, async () =>
            {
                _db.ChangeTracker.Clear();
                var lk = await LookupsAsync();
                var (entry, build) = await AnalyzeFullAsync(file, lk, duplicates);
                if (!entry.CanApply || build == null)
                {
                    outcome = new SeedApplyResult { Entry = entry, Messages = entry.Messages.Count > 0 ? entry.Messages : new[] { new ServiceMessage(CurriculumSeedMessages.NothingToDo) } };
                    return ServiceResult.Ok();
                }
                using (_db.BeginPlatformScope())
                {
                    // Standard subjects missing from the nomenclature (Kind = Subject; never subjects of an institution).
                    var subjectIds = build.SubjectCodes.Keys.Where(id => id > 0).ToDictionary(id => id, id => id);
                    var added = new List<string>();
                    if (build.MissingSubjects.Count > 0)
                    {
                        var order = await _db.StandardNomenclatureItems.Where(i => i.Kind == StandardKind.Subject).MaxAsync(i => (int?)i.DisplayOrder) ?? 0;
                        var created = new List<(int TempId, StandardNomenclatureItem Item)>();
                        foreach (var s in build.MissingSubjects)
                        {
                            order = Math.Min(order + 10, CurriculumLimits.MaxDisplayOrder);
                            var item = new StandardNomenclatureItem
                            {
                                Kind = StandardKind.Subject, Code = s.Code, Name = s.Name, ShortName = s.ShortName, DisplayOrder = order,
                                IsActive = true, CreatedAt = DateTime.UtcNow, CreatedByUserId = _tenant.UserId
                            };
                            _db.StandardNomenclatureItems.Add(item);
                            created.Add((s.Id, item));
                            added.Add(s.Code);
                        }
                        await _db.SaveChangesAsync();
                        foreach (var (tempId, item) in created) subjectIds[tempId] = item.Id;
                    }

                    CurriculumTemplate t;
                    if (entry.Action == SeedAction.UpdateDraft)
                    {
                        t = await _db.CurriculumTemplates
                            .Include(x => x.Grades).Include(x => x.Areas).Include(x => x.Components).Include(x => x.ReferenceTotals)
                            .Include(x => x.Items).ThenInclude(i => i.Hours).ThenInclude(h => h.Activities)
                            .AsSplitQuery().FirstAsync(x => x.Id == entry.TemplateId);
                        _db.CurriculumTemplateActivityHours.RemoveRange(t.Items.SelectMany(i => i.Hours).SelectMany(h => h.Activities));
                        _db.CurriculumTemplateItemHours.RemoveRange(t.Items.SelectMany(i => i.Hours));
                        _db.CurriculumTemplateItems.RemoveRange(t.Items);
                        _db.CurriculumTemplateReferenceTotals.RemoveRange(t.ReferenceTotals);
                        _db.CurriculumTemplateAreas.RemoveRange(t.Areas);
                        _db.CurriculumTemplateComponents.RemoveRange(t.Components);
                        _db.CurriculumTemplateGrades.RemoveRange(t.Grades);
                        await _db.SaveChangesAsync();
                        t.Items.Clear();
                        t.Grades.Clear();
                        t.Areas.Clear();
                        t.Components.Clear();
                        t.ReferenceTotals.Clear();
                        t.UpdatedAt = DateTime.UtcNow;
                        t.UpdatedByUserId = _tenant.UserId;
                    }
                    else
                    {
                        t = new CurriculumTemplate
                        {
                            InstitutionId = null, Code = entry.Code, VersionNumber = entry.CatalogVersion!.Value,
                            CreatedAt = DateTime.UtcNow, CreatedByUserId = _tenant.UserId
                        };
                        if (entry.Action == SeedAction.CreateVersion)
                        {
                            // Linked to the latest version of the family, as a new version created in the application.
                            var latest = await _db.CurriculumTemplates.AsNoTracking().Where(x => x.InstitutionId == null && x.Code == entry.Code)
                                .OrderByDescending(x => x.VersionNumber).Select(x => new { x.Id }).FirstAsync();
                            if (!await _db.CurriculumTemplates.AnyAsync(x => x.PreviousVersionId == latest.Id)) t.PreviousVersionId = latest.Id;
                        }
                        _db.CurriculumTemplates.Add(t);
                    }
                    CurriculumSeed.Fill(t, build, subjectIds, _tenant.UserId);
                    await _db.SaveChangesAsync();
                    var messages = new List<ServiceMessage>
                    {
                        new(entry.Action == SeedAction.UpdateDraft ? CurriculumSeedMessages.Updated : CurriculumSeedMessages.Created, t.VersionNumber)
                    };
                    messages.AddRange(added.Select(sc => new ServiceMessage(CurriculumSeedMessages.SubjectAdded, sc,
                        build.MissingSubjects.First(m => m.Code == sc).Name)));
                    outcome = new SeedApplyResult
                    {
                        Entry = entry, Applied = true, TemplateId = t.Id, Version = t.VersionNumber, AddedSubjects = added, Messages = messages
                    };
                }
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
            if (!tx.Succeeded) return ServiceResult<SeedApplyResult>.From(tx);
            return ServiceResult<SeedApplyResult>.Ok(outcome!);
        }

        // ------------------------------------------------------------------ review

        public async Task<ServiceResult> ConfirmContentAsync(int templateId, bool confirmed)
        {
            if (!Allowed) return ServiceResult.Forbidden();
            return await CurriculumTx.RunAsync(_db, null, async () =>
            {
                _db.ChangeTracker.Clear();
                var t = await _db.CurriculumTemplates.FirstOrDefaultAsync(x => x.Id == templateId && x.InstitutionId == null);
                if (t == null) return ServiceResult.NotFound();
                if (t.Status != CurriculumTemplateStatus.Draft) return ServiceResult.Fail(ServiceErrorKind.Conflict, CurriculumSeedMessages.ConfirmOnlyDraft);
                t.ContentVerifiedAt = confirmed ? DateTime.UtcNow : null;
                t.ContentVerifiedByUserId = confirmed ? _tenant.UserId : null;
                using (_db.BeginPlatformScope()) await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
        }
    }
}
