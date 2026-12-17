using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.Curriculum;
using DocumentPortal.Models.Structure;
using DocumentPortal.Models.Subjects;
using DocumentPortal.Services.Structure;
using DocumentPortal.Services.Subjects;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Curriculum;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Curriculum
{
    /// <summary>State of the association of a standard element with the own nomenclature of the institution.</summary>
    public enum MappingStatus
    {
        /// <summary>An own element has the same code and no other association.</summary>
        AutoByCode = 1,
        /// <summary>An own element was associated before (confirmed mapping).</summary>
        PreviouslyMapped = 2,
        /// <summary>No element with the code; one with the same name exists (suggested, never chosen automatically).</summary>
        NeedsManual = 3,
        /// <summary>Nothing corresponds in the institution.</summary>
        Missing = 4,
        /// <summary>Contradictory candidates: the element with the code is associated with another standard element, or several have the name.</summary>
        Ambiguous = 5
    }

    public sealed record MappingRow(
        StandardKind Kind, int StandardId, string StandardCode, string StandardName, bool Required, MappingStatus Status,
        IReadOnlyList<LocalOption> Candidates, int? SuggestedId, int? SelectedId, bool Create, bool CanCreate, string? Note)
    {
        public bool IsResolved => SelectedId != null || Create;
    }

    public sealed record TakeoverCreation(StandardKind Kind, string Code, string Name);

    public sealed class TakeoverPreview
    {
        public CurriculumTemplate Template { get; init; } = null!;
        public IReadOnlyList<VersionRow> Versions { get; init; } = Array.Empty<VersionRow>();
        public IReadOnlyList<byte> AvailableGrades { get; init; } = Array.Empty<byte>();
        public IReadOnlyList<byte> SelectedGrades { get; init; } = Array.Empty<byte>();
        public IReadOnlyList<MappingRow> Rows { get; init; } = Array.Empty<MappingRow>();
        public int LineCount { get; init; }
        public string Code { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public IReadOnlyList<TakeoverCreation> Creations { get; init; } = Array.Empty<TakeoverCreation>();
        public IReadOnlyList<MappingRow> NewAssociations { get; init; } = Array.Empty<MappingRow>();
        public int Unresolved => Rows.Count(r => r.Required && !r.IsResolved);
        public string? TakenOverAs { get; init; }
    }

    public interface ICurriculumTakeoverService
    {
        /// <summary>The dialog state for the chosen version, grades and choices (nothing is saved).</summary>
        Task<ServiceResult<TakeoverPreview>> PreviewAsync(TakeoverInput input);

        /// <summary>
        /// Creates, in one transaction, the missing elements chosen for creation, remembers the confirmed associations and
        /// creates the institutional copy (Draft, independent, SourceTemplateId = the global version). Refused while a required
        /// association is unresolved or if the version was already taken over.
        /// </summary>
        Task<ServiceResult<int>> ConfirmAsync(TakeoverInput input);
    }

    public class CurriculumTakeoverService : ICurriculumTakeoverService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;
        private readonly ICurriculumTemplateService _templates;

        public CurriculumTakeoverService(ApplicationDbContext db, ITenantContext tenant, ICurriculumTemplateService templates)
        {
            _db = db;
            _tenant = tenant;
            _templates = templates;
        }

        private CurriculumPermissions Permissions => CurriculumPermissions.For(_tenant);

        private async Task<CurriculumTemplate?> LoadAsync(int id) =>
            await _db.CurriculumTemplates.AsNoTracking()
                .Include(t => t.Grades)
                .Include(t => t.Areas)
                .Include(t => t.Components)
                .Include(t => t.ReferenceTotals)
                .Include(t => t.Items).ThenInclude(i => i.Hours)
                .AsSplitQuery()
                .FirstOrDefaultAsync(t => t.Id == id && t.InstitutionId == null && t.Status == CurriculumTemplateStatus.Published);

        public async Task<ServiceResult<TakeoverPreview>> PreviewAsync(TakeoverInput input)
        {
            if (!Permissions.CanManage || _tenant.InstitutionId == null) return ServiceResult<TakeoverPreview>.Forbidden();
            var t = await LoadAsync(input.TemplateId);
            if (t == null) return ServiceResult<TakeoverPreview>.NotFound();
            return ServiceResult<TakeoverPreview>.Ok(await BuildAsync(t, input));
        }

        private async Task<TakeoverPreview> BuildAsync(CurriculumTemplate t, TakeoverInput input)
        {
            var std = await StandardLookup.LoadAsync(_db);
            var available = t.Grades.Select(g => g.GradeNumber).OrderBy(g => g).ToList();
            var selected = input.GradesChosen ? input.Grades.Where(available.Contains).Distinct().OrderBy(g => g).ToList() : available;
            var gradeIds = t.Grades.Where(g => selected.Contains(g.GradeNumber)).Select(g => g.Id).ToHashSet();
            var items = t.Items.Where(i => i.Hours.Any(h => gradeIds.Contains(h.CurriculumTemplateGradeId))).ToList();

            // Standard elements used by the template (header, then the subjects of the chosen grades).
            var needed = new List<(StandardNomenclatureItem Item, bool Required)>();
            void Add(StandardKind kind, string? code)
            {
                var s = std.Find(kind, code);
                if (s != null && needed.All(n => n.Item.Id != s.Id)) needed.Add((s, true));
            }
            Add(StandardKind.Cycle, t.EducationCycleCode);
            Add(StandardKind.Track, t.EducationTrackCode);
            Add(StandardKind.Profile, t.ProfileCode);
            Add(StandardKind.Specialization, t.SpecializationCode);
            Add(StandardKind.StudyRegime, t.StudyRegimeCode);
            foreach (var s in items.Where(i => i.StandardSubjectId != null).Select(i => std.ById[i.StandardSubjectId!.Value])
                         .OrderBy(s => s.Name))
                if (needed.All(n => n.Item.Id != s.Id)) needed.Add((s, true));

            var locals = await LocalsAsync();
            var p = Permissions;
            var choices = input.Rows.ToDictionary(r => (r.Kind, r.StandardId));
            var rows = new List<MappingRow>();
            foreach (var (s, required) in needed)
            {
                var candidates = locals[s.Kind];
                var (status, auto, suggested, note) = Classify(s, candidates);
                choices.TryGetValue((s.Kind, s.Id), out var choice);
                int? selectedId = choice != null ? choice.LocalId : auto;
                if (selectedId != null && candidates.All(c => c.Id != selectedId)) selectedId = null;
                var canCreate = CanCreate(s, candidates, p, rows);
                var create = choice is { Create: true } && selectedId == null && canCreate;
                rows.Add(new MappingRow(s.Kind, s.Id, s.Code, s.Name, required, status, candidates, suggested, selectedId, create, canCreate, note));
            }

            var code = string.IsNullOrWhiteSpace(input.Code) ? t.Code : input.Code.Trim().ToUpperInvariant();
            var name = string.IsNullOrWhiteSpace(input.Name) ? t.Name : input.Name.Trim();
            var takenOver = await _db.CurriculumTemplates.AsNoTracking()
                .Where(x => x.InstitutionId == _tenant.InstitutionId && x.SourceTemplateId == t.Id)
                .Select(x => x.Code + " v" + x.VersionNumber).FirstOrDefaultAsync();
            var versions = await _db.CurriculumTemplates.AsNoTracking()
                .Where(x => x.InstitutionId == null && x.Code == t.Code && x.Status == CurriculumTemplateStatus.Published)
                .OrderByDescending(x => x.VersionNumber)
                .Select(x => new VersionRow(x.Id, x.VersionNumber, x.Status, x.IsOfficial,
                    CurriculumTemplateEligibilityService.Cohorts(x.ApplicableFromCohortYear, x.ApplicableToCohortYear),
                    x.PublishedAt, x.UpdatedAt ?? x.CreatedAt, x.PreviousVersionId)).ToListAsync();
            return new TakeoverPreview
            {
                Template = t, Versions = versions, AvailableGrades = available, SelectedGrades = selected, Rows = rows,
                LineCount = items.Count, Code = code, Name = name, TakenOverAs = takenOver,
                Creations = rows.Where(r => r.Create).Select(r => new TakeoverCreation(r.Kind, r.StandardCode, r.StandardName)).ToList(),
                NewAssociations = rows.Where(r => r.SelectedId != null && r.Candidates.First(c => c.Id == r.SelectedId).StandardItemId != r.StandardId).ToList()
            };
        }

        /// <summary>
        /// Previous association first; then the code (only if that element has no other association); equal names are only
        /// suggested. Names that are merely similar are never used.
        /// </summary>
        internal static (MappingStatus Status, int? Auto, int? Suggested, string? Note) Classify(StandardNomenclatureItem s, IReadOnlyList<LocalOption> candidates)
        {
            var previous = candidates.FirstOrDefault(c => c.StandardItemId == s.Id);
            if (previous != null) return (MappingStatus.PreviouslyMapped, previous.Id, null, null);
            var byCode = candidates.FirstOrDefault(c => string.Equals(c.Code, s.Code, StringComparison.OrdinalIgnoreCase));
            var name = CurriculumText.NormalizeName(s.Name);
            var byName = candidates.Where(c => CurriculumText.NormalizeName(c.Name) == name).ToList();
            if (byCode != null)
            {
                if (byCode.StandardItemId != null) return (MappingStatus.Ambiguous, null, null, byCode.Name);
                if (byName.Any(n => n.Id != byCode.Id)) return (MappingStatus.Ambiguous, null, null, byName.First(n => n.Id != byCode.Id).Name);
                return (MappingStatus.AutoByCode, byCode.Id, null, null);
            }
            var free = byName.Where(n => n.StandardItemId == null).ToList();
            if (byName.Count > 1) return (MappingStatus.Ambiguous, null, null, string.Join(", ", byName.Select(n => n.Name)));
            if (free.Count == 1) return (MappingStatus.NeedsManual, null, free[0].Id, free[0].Name);
            return byName.Count == 1 ? (MappingStatus.Ambiguous, null, null, byName[0].Name) : (MappingStatus.Missing, null, null, null);
        }

        /// <summary>Creation needs the right on the nomenclature, a free code and name, and (profiles, specializations) a resolved parent.</summary>
        private static bool CanCreate(StandardNomenclatureItem s, IReadOnlyList<LocalOption> candidates, CurriculumPermissions p, IReadOnlyList<MappingRow> previous)
        {
            var allowed = s.Kind == StandardKind.Subject ? p.CanCreateSubjects : p.CanCreateStructure;
            if (!allowed) return false;
            var name = CurriculumText.NormalizeName(s.Name);
            if (candidates.Any(c => string.Equals(c.Code, s.Code, StringComparison.OrdinalIgnoreCase) || CurriculumText.NormalizeName(c.Name) == name)) return false;
            if (s.Kind is StandardKind.Profile or StandardKind.Specialization)
            {
                var parentKind = s.Kind == StandardKind.Profile ? StandardKind.Track : StandardKind.Profile;
                return previous.Any(r => r.Kind == parentKind && r.StandardId == s.ParentId && r.IsResolved);
            }
            return true;
        }

        private async Task<Dictionary<StandardKind, IReadOnlyList<LocalOption>>> LocalsAsync() => new()
        {
            [StandardKind.Cycle] = await _db.EducationCycles.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.DisplayOrder)
                .Select(x => new LocalOption(x.Id, x.Code, x.Name, x.IsActive, null, x.StandardItemId, x.GradeFrom, x.GradeTo)).ToListAsync(),
            [StandardKind.Track] = await _db.EducationTracks.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.DisplayOrder)
                .Select(x => new LocalOption(x.Id, x.Code, x.Name, x.IsActive, null, x.StandardItemId, null, null)).ToListAsync(),
            [StandardKind.Profile] = await _db.Profiles.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.DisplayOrder)
                .Select(x => new LocalOption(x.Id, x.Code, x.Name, x.IsActive, x.EducationTrackId, x.StandardItemId, null, null)).ToListAsync(),
            [StandardKind.Specialization] = await _db.Specializations.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.DisplayOrder)
                .Select(x => new LocalOption(x.Id, x.Code, x.Name, x.IsActive, x.ProfileId, x.StandardItemId, null, null)).ToListAsync(),
            [StandardKind.StudyRegime] = await _db.StudyRegimes.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.DisplayOrder)
                .Select(x => new LocalOption(x.Id, x.Code, x.Name, x.IsActive, null, x.StandardItemId, null, null)).ToListAsync(),
            [StandardKind.Subject] = await _db.Subjects.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name)
                .Select(x => new LocalOption(x.Id, x.Code, x.Name, x.IsActive, null, x.StandardItemId, null, null)).ToListAsync()
        };

        public async Task<ServiceResult<int>> ConfirmAsync(TakeoverInput input)
        {
            var p = Permissions;
            if (!p.CanManage || _tenant.InstitutionId == null) return ServiceResult<int>.Forbidden();
            var institutionId = _tenant.InstitutionId.Value;
            var code = CurriculumText.Code(input.Code) ?? "";
            if (code.Length == 0 || code.Length > Data.Configurations.Curriculum.CurriculumLimits.TemplateCode || !CurriculumText.ValidCode(code))
                return ServiceResult<int>.Fail(ServiceErrorKind.Validation, CurriculumMessages.CodeInvalid, nameof(TakeoverInput.Code));
            var name = CurriculumText.Trim(input.Name);
            if (name == null) return ServiceResult<int>.Fail(ServiceErrorKind.Validation, CurriculumMessages.NameRequired, nameof(TakeoverInput.Name));

            return await InstitutionTx.RunAsync(_db, institutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var t = await LoadAsync(input.TemplateId);
                if (t == null) return ServiceResult<int>.Fail(ServiceErrorKind.Conflict, CurriculumMessages.NotPublished);
                var preview = await BuildAsync(t, input);
                if (preview.TakenOverAs != null)
                    return ServiceResult<int>.Fail(ServiceErrorKind.Conflict, new ServiceMessage(CurriculumMessages.AlreadyTakenOver, preview.TakenOverAs));
                if (preview.SelectedGrades.Count == 0) return ServiceResult<int>.Fail(ServiceErrorKind.Validation, CurriculumMessages.NoGrades);
                var unresolved = preview.Rows.Where(r => r.Required && !r.IsResolved).ToList();
                // A creation refused by CanCreate leaves the row unresolved, so it is reported here as well.
                if (unresolved.Count > 0)
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation,
                        new ServiceMessage(CurriculumMessages.UnresolvedMappings, string.Join(", ", unresolved.Select(r => r.StandardName))));
                if (await _db.CurriculumTemplates.AnyAsync(x => x.InstitutionId == institutionId && x.Code == code))
                    return ServiceResult<int>.Fail(ServiceErrorKind.Validation, CurriculumMessages.CodeExists, nameof(TakeoverInput.Code));

                var std = await StandardLookup.LoadAsync(_db);
                var resolved = new Dictionary<(StandardKind, int), int>();
                var now = DateTime.UtcNow;
                // Creations in hierarchical order: cycles, tracks, profiles, specializations, regimes, subjects.
                foreach (var row in preview.Rows.OrderBy(r => r.Kind))
                {
                    if (row.SelectedId != null)
                    {
                        var failure = await AssociateAsync(row.Kind, row.SelectedId.Value, row.StandardId, std);
                        if (failure != null) return ServiceResult<int>.From(failure);
                        resolved[(row.Kind, row.StandardId)] = row.SelectedId.Value;
                        continue;
                    }
                    if (!row.Create) continue;
                    var s = std.ById[row.StandardId];
                    var created = await CreateLocalAsync(s, resolved, institutionId, now);
                    if (created == null) return ServiceResult<int>.Fail(ServiceErrorKind.Validation, new ServiceMessage(CurriculumMessages.CannotCreate, s.Name));
                    resolved[(row.Kind, row.StandardId)] = created.Value;
                }

                int? Local(StandardKind kind, string? stdCode)
                {
                    var s = std.Find(kind, stdCode);
                    return s != null && resolved.TryGetValue((kind, s.Id), out var id) ? id : null;
                }
                var subjectMap = resolved.Where(r => r.Key.Item1 == StandardKind.Subject).ToDictionary(r => r.Key.Item2, r => r.Value);
                var copy = ((CurriculumTemplateService)_templates).Copy(t, institutionId, code, name, preview.SelectedGrades, subjectMap);
                copy.SourceTemplateId = t.Id;
                copy.EducationCycleId = Local(StandardKind.Cycle, t.EducationCycleCode);
                copy.EducationTrackId = Local(StandardKind.Track, t.EducationTrackCode);
                copy.ProfileId = Local(StandardKind.Profile, t.ProfileCode);
                copy.SpecializationId = Local(StandardKind.Specialization, t.SpecializationCode);
                copy.StudyRegimeId = Local(StandardKind.StudyRegime, t.StudyRegimeCode);
                // A copy is never official: the provenance (SourceTemplateId) shows where it comes from.
                copy.IsOfficial = false;
                copy.IsModifiedFromSource = false;
                _db.CurriculumTemplates.Add(copy);
                await _db.SaveChangesAsync();
                return ServiceResult<int>.Ok(copy.Id);
            }, () => ServiceResult<int>.Fail(ServiceErrorKind.Conflict, CurriculumMessages.CodeExists, nameof(TakeoverInput.Code)));
        }

        /// <summary>Remembers the association (StandardItemId); refused if the element is associated with another standard element.</summary>
        private async Task<ServiceResult?> AssociateAsync(StandardKind kind, int localId, int standardId, StandardLookup std)
        {
            CodedEntity? coded = kind switch
            {
                StandardKind.Cycle => await _db.EducationCycles.FirstOrDefaultAsync(x => x.Id == localId && x.IsActive),
                StandardKind.Track => await _db.EducationTracks.FirstOrDefaultAsync(x => x.Id == localId && x.IsActive),
                StandardKind.Profile => await _db.Profiles.FirstOrDefaultAsync(x => x.Id == localId && x.IsActive),
                StandardKind.Specialization => await _db.Specializations.FirstOrDefaultAsync(x => x.Id == localId && x.IsActive),
                StandardKind.StudyRegime => await _db.StudyRegimes.FirstOrDefaultAsync(x => x.Id == localId && x.IsActive),
                _ => null
            };
            Subject? subject = kind == StandardKind.Subject ? await _db.Subjects.FirstOrDefaultAsync(x => x.Id == localId && x.IsActive) : null;
            if (coded == null && subject == null) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.LocalInvalid);
            var current = coded?.StandardItemId ?? subject?.StandardItemId;
            if (current != null && current != standardId)
                return ServiceResult.Fail(ServiceErrorKind.Validation,
                    new ServiceMessage(CurriculumMessages.LocalAlreadyMapped, coded?.Name ?? subject!.Name, std.ById[current.Value].Name));
            if (current == standardId) return null;
            // The standard element moves from another own element (the user chose a different one): the old association ends.
            await ClearAsync(kind, standardId);
            if (coded != null) coded.StandardItemId = standardId; else subject!.StandardItemId = standardId;
            await _db.SaveChangesAsync();
            return null;
        }

        private async Task ClearAsync(StandardKind kind, int standardId)
        {
            switch (kind)
            {
                case StandardKind.Cycle: foreach (var x in await _db.EducationCycles.Where(x => x.StandardItemId == standardId).ToListAsync()) x.StandardItemId = null; break;
                case StandardKind.Track: foreach (var x in await _db.EducationTracks.Where(x => x.StandardItemId == standardId).ToListAsync()) x.StandardItemId = null; break;
                case StandardKind.Profile: foreach (var x in await _db.Profiles.Where(x => x.StandardItemId == standardId).ToListAsync()) x.StandardItemId = null; break;
                case StandardKind.Specialization: foreach (var x in await _db.Specializations.Where(x => x.StandardItemId == standardId).ToListAsync()) x.StandardItemId = null; break;
                case StandardKind.StudyRegime: foreach (var x in await _db.StudyRegimes.Where(x => x.StandardItemId == standardId).ToListAsync()) x.StandardItemId = null; break;
                case StandardKind.Subject: foreach (var x in await _db.Subjects.Where(x => x.StandardItemId == standardId).ToListAsync()) x.StandardItemId = null; break;
            }
            await _db.SaveChangesAsync();
        }

        /// <summary>Creates the own element from the standard one (code, name), already associated with it.</summary>
        private async Task<int?> CreateLocalAsync(StandardNomenclatureItem s, IReadOnlyDictionary<(StandardKind, int), int> resolved, int institutionId, DateTime now)
        {
            var userId = _tenant.UserId;
            var p = Permissions;
            if (s.Kind == StandardKind.Subject ? !p.CanCreateSubjects : !p.CanCreateStructure) return null;
            var name = s.Name;
            async Task<int> Order<T>(IQueryable<T> q) where T : StructureEntity => (await q.MaxAsync(x => (int?)x.DisplayOrder) ?? 0) + 10;
            switch (s.Kind)
            {
                case StandardKind.Cycle:
                {
                    if (await _db.EducationCycles.AnyAsync(x => x.Code == s.Code || x.Name == name)) return null;
                    var cycle = new EducationCycle
                    {
                        InstitutionId = institutionId, Code = s.Code, Name = name, GradeFrom = s.GradeFrom ?? 0, GradeTo = s.GradeTo ?? 0,
                        Color = "#DCE8FB", StandardItemId = s.Id, IsActive = true, CreatedAt = now, CreatedByUserId = userId,
                        DisplayOrder = Math.Min(await Order(_db.EducationCycles), 9999)
                    };
                    for (var g = cycle.GradeFrom; g <= cycle.GradeTo; g++) cycle.GradeLevels.Add(EducationCycleService.NewLevel(g, institutionId, userId));
                    _db.EducationCycles.Add(cycle);
                    await _db.SaveChangesAsync();
                    return cycle.Id;
                }
                case StandardKind.Track:
                {
                    if (await _db.EducationTracks.AnyAsync(x => x.Code == s.Code || x.Name == name)) return null;
                    var track = new EducationTrack
                    {
                        InstitutionId = institutionId, Code = s.Code, Name = name, StandardItemId = s.Id, IsActive = true, CreatedAt = now,
                        CreatedByUserId = userId, DisplayOrder = Math.Min(await Order(_db.EducationTracks), 9999)
                    };
                    // The track is used in the cycle of the template (when the cycle is known).
                    var cycleId = resolved.Where(r => r.Key.Item1 == StandardKind.Cycle).Select(r => (int?)r.Value).FirstOrDefault();
                    if (cycleId != null) track.Cycles.Add(new EducationTrackCycle { InstitutionId = institutionId, EducationCycleId = cycleId.Value });
                    _db.EducationTracks.Add(track);
                    await _db.SaveChangesAsync();
                    return track.Id;
                }
                case StandardKind.Profile:
                {
                    if (s.ParentId == null || !resolved.TryGetValue((StandardKind.Track, s.ParentId.Value), out var trackId)) return null;
                    if (await _db.Profiles.AnyAsync(x => x.Code == s.Code || x.EducationTrackId == trackId && x.Name == name)) return null;
                    var profile = new Profile
                    {
                        InstitutionId = institutionId, EducationTrackId = trackId, Code = s.Code, Name = name, StandardItemId = s.Id,
                        IsActive = true, CreatedAt = now, CreatedByUserId = userId, DisplayOrder = Math.Min(await Order(_db.Profiles), 9999)
                    };
                    _db.Profiles.Add(profile);
                    await _db.SaveChangesAsync();
                    return profile.Id;
                }
                case StandardKind.Specialization:
                {
                    if (s.ParentId == null || !resolved.TryGetValue((StandardKind.Profile, s.ParentId.Value), out var profileId)) return null;
                    if (await _db.Specializations.AnyAsync(x => x.Code == s.Code || x.ProfileId == profileId && x.Name == name)) return null;
                    var spec = new Specialization
                    {
                        InstitutionId = institutionId, ProfileId = profileId, Code = s.Code, Name = name, ShortName = s.ShortName,
                        StandardItemId = s.Id, IsActive = true, CreatedAt = now, CreatedByUserId = userId,
                        DisplayOrder = Math.Min(await Order(_db.Specializations), 9999)
                    };
                    _db.Specializations.Add(spec);
                    await _db.SaveChangesAsync();
                    return spec.Id;
                }
                case StandardKind.StudyRegime:
                {
                    if (await _db.StudyRegimes.AnyAsync(x => x.Code == s.Code || x.Name == name)) return null;
                    var regime = new StudyRegime
                    {
                        InstitutionId = institutionId, Code = s.Code, Name = name, StandardItemId = s.Id, IsActive = true, CreatedAt = now,
                        CreatedByUserId = userId, DisplayOrder = Math.Min(await Order(_db.StudyRegimes), 9999)
                    };
                    _db.StudyRegimes.Add(regime);
                    await _db.SaveChangesAsync();
                    return regime.Id;
                }
                case StandardKind.Subject:
                {
                    if (await _db.Subjects.AnyAsync(x => x.Code == s.Code || x.Name == name)) return null;
                    var used = await _db.Subjects.Select(x => x.Color).ToListAsync();
                    var subject = new Subject
                    {
                        InstitutionId = institutionId, Code = s.Code, Name = name,
                        Abbreviation = (s.ShortName ?? s.Code).Length > 10 ? (s.ShortName ?? s.Code)[..10] : s.ShortName ?? s.Code,
                        Color = SubjectService.Palette.FirstOrDefault(c => !used.Contains(c, StringComparer.OrdinalIgnoreCase)) ?? SubjectService.Palette[used.Count % SubjectService.Palette.Count],
                        DifficultyLevel = DifficultyLevel.Medium, StandardItemId = s.Id, IsActive = true, CreatedAt = now, CreatedByUserId = userId,
                        DisplayOrder = Math.Min((await _db.Subjects.MaxAsync(x => (int?)x.DisplayOrder) ?? 0) + 10, 9999)
                    };
                    subject.ActivityTypes.Add(new SubjectActivityType
                    {
                        InstitutionId = institutionId, ActivityTypeId = ActivityType.SystemTypes.First(a => a.Code == ActivityType.Theory).Id,
                        CreatedAt = now, CreatedByUserId = userId
                    });
                    _db.Subjects.Add(subject);
                    await _db.SaveChangesAsync();
                    return subject.Id;
                }
                default:
                    return null;
            }
        }
    }
}
