using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Data.Configurations.Curriculum;
using DocumentPortal.Models.Curriculum;
using DocumentPortal.Services.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Curriculum
{
    public sealed record EditorOption(int Id, string Code, string Name, bool IsActive);

    /// <summary>A subject offered by "Add subject": standard (global templates) or of the institution, with its standard association.</summary>
    public sealed record EditorSubject(int Id, string Code, string Name, string? ShortName, bool IsActive, int? StandardItemId,
        IReadOnlyList<int> UsedInAreas);

    public sealed record EditorStandardSubject(int Id, string Code, string Name, string? ShortName, bool IsActive);

    public sealed class EditorInfo
    {
        public int Id { get; init; }
        public string Code { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public int VersionNumber { get; init; }
        public CurriculumTemplateStatus Status { get; init; }
        public bool IsGlobal { get; init; }
        public bool IsOfficial { get; init; }
        public string? CycleName { get; init; }
        public string? SpecializationName { get; init; }
        public string? ProfileName { get; init; }
        public string? RegimeName { get; init; }
        public byte CycleFrom { get; init; }
        public byte CycleTo { get; init; }
        public string? SourceDocument { get; init; }
        public string? SourceUrl { get; init; }
    }

    /// <summary>Everything the editor needs: the content, the header, the rights and the choices of its dialogs.</summary>
    public sealed class EditorView
    {
        public EditorInfo Info { get; init; } = null!;
        public EditorDocument Document { get; init; } = null!;
        public bool CanEdit { get; init; }
        public bool CanPublish { get; init; }
        public bool CanNewVersion { get; init; }
        public IReadOnlyList<EditorOption> Components { get; init; } = Array.Empty<EditorOption>();
        public IReadOnlyList<EditorOption> Areas { get; init; } = Array.Empty<EditorOption>();
        public IReadOnlyList<EditorStandardSubject> StandardSubjects { get; init; } = Array.Empty<EditorStandardSubject>();
        /// <summary>Subjects offered by "Add subject": the standard ones (global template) or those of the institution.</summary>
        public IReadOnlyList<EditorSubject> Subjects { get; init; } = Array.Empty<EditorSubject>();
        public IReadOnlyList<EditorOption> ActivityTypes { get; init; } = Array.Empty<EditorOption>();
        /// <summary>Activity types defined for each subject of the institution (stage 2.4).</summary>
        public IReadOnlyDictionary<int, IReadOnlyList<int>> SubjectActivities { get; init; } = new Dictionary<int, IReadOnlyList<int>>();
        public IReadOnlyDictionary<byte, string> GradeNames { get; init; } = new Dictionary<byte, string>();
    }

    public sealed class EditorSaveResult
    {
        public EditorDocument Document { get; init; } = null!;
        /// <summary>Row numbers given to the rows added in the editor (temporary negative key → row number).</summary>
        public IReadOnlyDictionary<int, int> KeyMap { get; init; } = new Dictionary<int, int>();
    }

    /// <summary>The matrix editor of a template: loads its content and saves the changes of the editor in one transaction.</summary>
    public interface ICurriculumEditorService
    {
        Task<ServiceResult<EditorView>> GetAsync(int templateId);
        Task<ServiceResult<(CurriculumTemplate Template, EditorDocument Document)>> LoadDocumentAsync(int templateId);
        /// <summary>
        /// Applies the changes to a draft. The row version of the template is checked: every save changes it, so two users
        /// never overwrite each other's changes, whatever rows they changed.
        /// </summary>
        Task<ServiceResult<EditorSaveResult>> SaveAsync(int templateId, EditorChanges changes);
    }

    public class CurriculumEditorService : ICurriculumEditorService
    {
        public const string CellInvalid = "{0}, grade {1}: invalid value. Use hours between 0 and 60 (e.g. 0.5), an interval with the minimum not above the maximum, or at most 2000 annual hours.";
        public const string CellDuplicate = "{0}, grade {1}: the cell is given twice.";
        public const string GradeUnknown = "{0}: grade {1} is not among the grades of the plan.";
        public const string ComponentUnknown = "The component is not available.";
        public const string AreaUnknown = "The curricular area is not available.";
        public const string PositionUnknown = "Unknown generic position.";
        public const string ActivitiesGlobal = "A global template does not distribute the hours on activity types.";
        public const string ReferenceInvalid = "Invalid reference total for grade {0}.";
        public const string TextTooLong = "{0}: a text is too long.";
        public const string RowUnknown = "A row of the plan no longer exists. Reload the editor.";

        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public CurriculumEditorService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        private CurriculumPermissions Permissions => CurriculumPermissions.For(_tenant);

        // ------------------------------------------------------------------ load

        private IQueryable<CurriculumTemplate> Full(bool tracking) =>
            (tracking ? _db.CurriculumTemplates : _db.CurriculumTemplates.AsNoTracking())
                .Include(x => x.Grades)
                .Include(x => x.Items).ThenInclude(i => i.Hours).ThenInclude(h => h.Activities)
                .Include(x => x.Items).ThenInclude(i => i.StandardSubject)
                .Include(x => x.Items).ThenInclude(i => i.Subject)
                .Include(x => x.Areas)
                .Include(x => x.Components)
                .Include(x => x.ReferenceTotals)
                .AsSplitQuery();

        public async Task<ServiceResult<(CurriculumTemplate Template, EditorDocument Document)>> LoadDocumentAsync(int templateId)
        {
            var t = await Full(false).FirstOrDefaultAsync(x => x.Id == templateId);
            if (t == null || !CurriculumTemplateService.IsVisible(t, Permissions, _tenant.InstitutionId))
                return ServiceResult<(CurriculumTemplate, EditorDocument)>.NotFound();
            var componentOrder = await _db.CurriculumComponents.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.DisplayOrder);
            var areaOrder = await _db.CurriculumAreas.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.DisplayOrder);
            return ServiceResult<(CurriculumTemplate, EditorDocument)>.Ok((t, ToDocument(t, componentOrder, areaOrder)));
        }

        /// <summary>The content of a template as rows of the matrix.</summary>
        internal static EditorDocument ToDocument(CurriculumTemplate t, IReadOnlyDictionary<int, int> componentOrder, IReadOnlyDictionary<int, int> areaOrder)
        {
            var gradeById = t.Grades.ToDictionary(g => g.Id, g => g.GradeNumber);
            var components = t.Components.OrderBy(c => c.DisplayOrder).Select(c => c.CurriculumComponentId).ToList();
            components.AddRange(t.Items.Where(i => i.CurriculumComponentId != null).Select(i => i.CurriculumComponentId!.Value)
                .Distinct().Where(c => !components.Contains(c)).OrderBy(c => componentOrder.GetValueOrDefault(c)).ThenBy(c => c));
            if (t.Items.Any(i => i.CurriculumComponentId == null) || components.Count == 0) components.Add(0);
            var position = components.Select((c, i) => (c, i)).ToDictionary(x => x.c, x => x.i);

            var areas = t.Areas.OrderBy(a => a.DisplayOrder).Select(a => a.CurriculumAreaId).ToList();
            areas.AddRange(t.Items.Where(i => i.CurriculumAreaId != null).Select(i => i.CurriculumAreaId!.Value)
                .Distinct().Where(a => !areas.Contains(a)).OrderBy(a => areaOrder.GetValueOrDefault(a)).ThenBy(a => a));

            var rows = t.Items.GroupBy(i => i.RowNumber).Select(g =>
            {
                var items = g.OrderBy(i => position.GetValueOrDefault(i.CurriculumComponentId ?? 0)).ThenBy(i => i.Id).ToList();
                var first = items[0];
                var row = new EditorRow
                {
                    Key = g.Key, AreaId = first.CurriculumAreaId, StandardSubjectId = first.StandardSubjectId, SubjectId = first.SubjectId,
                    Label = first.Label, PositionCode = first.PositionCode, ActivityTypeId = first.ActivityTypeId, Requirement = first.Requirement,
                    Notes = items.Select(i => i.Notes).FirstOrDefault(n => !string.IsNullOrEmpty(n)), Order = items.Min(i => i.DisplayOrder),
                    TeacherGroup = items.Select(i => i.TeacherGroupCode).FirstOrDefault(c => !string.IsNullOrEmpty(c))
                };
                foreach (var item in items)
                foreach (var h in item.Hours.Where(h => gradeById.ContainsKey(h.CurriculumTemplateGradeId)).OrderBy(h => gradeById[h.CurriculumTemplateGradeId]))
                    row.Cells.Add(new EditorCell
                    {
                        ComponentId = item.CurriculumComponentId ?? 0, Grade = gradeById[h.CurriculumTemplateGradeId], Kind = h.ValueKind,
                        NotApplicable = h.IsNotApplicable, Weekly = h.WeeklyHours, Min = h.MinWeeklyHours, Max = h.MaxWeeklyHours, Annual = h.AnnualHours,
                        // A line of the row with another requirement keeps it on its cells.
                        Requirement = h.Requirement ?? (item.Requirement != first.Requirement ? item.Requirement : null),
                        Notes = h.Notes, MethodNotes = h.MethodNotes,
                        Activities = h.Activities.OrderBy(a => a.ActivityTypeId).Select(a => new EditorActivity { ActivityTypeId = a.ActivityTypeId, Weekly = a.WeeklyHours }).ToList()
                    });
                return row;
            }).OrderBy(r => r.Order).ThenBy(r => r.Key).ToList();

            var grades = t.Grades.OrderBy(g => g.DisplayOrder).ThenBy(g => g.GradeNumber).Select(g => g.GradeNumber).ToList();
            return new EditorDocument
            {
                TemplateId = t.Id, RowVersion = Convert.ToBase64String(t.RowVersion), Grades = grades, Components = components, Areas = areas, Rows = rows,
                References = t.ReferenceTotals.Where(r => gradeById.ContainsKey(r.CurriculumTemplateGradeId))
                    .OrderBy(r => gradeById[r.CurriculumTemplateGradeId]).ThenBy(r => r.CurriculumAreaId).ThenBy(r => r.CurriculumComponentId)
                    .Select(r => new EditorReference
                    {
                        Grade = gradeById[r.CurriculumTemplateGradeId], ComponentId = r.CurriculumComponentId, AreaId = r.CurriculumAreaId,
                        Weekly = r.WeeklyHours, Min = r.MinWeeklyHours, Max = r.MaxWeeklyHours, Notes = r.Notes
                    }).ToList()
            };
        }

        public async Task<ServiceResult<EditorView>> GetAsync(int templateId)
        {
            var loaded = await LoadDocumentAsync(templateId);
            if (!loaded.Succeeded) return ServiceResult<EditorView>.From(loaded);
            var (t, doc) = loaded.Value;
            var p = Permissions;
            var std = await StandardLookup.LoadAsync(_db);
            var global = t.InstitutionId == null;

            byte from = 0, to = 14;
            string? cycleName, specName, profileName, regimeName;
            if (global)
            {
                var cycle = std.Find(StandardKind.Cycle, t.EducationCycleCode);
                (from, to) = (cycle?.GradeFrom ?? 0, cycle?.GradeTo ?? 14);
                cycleName = cycle?.Name;
                specName = std.Name(StandardKind.Specialization, t.SpecializationCode);
                profileName = std.Name(StandardKind.Profile, t.ProfileCode);
                regimeName = std.Name(StandardKind.StudyRegime, t.StudyRegimeCode);
            }
            else
            {
                var cycle = await _db.EducationCycles.AsNoTracking().FirstOrDefaultAsync(c => c.Id == t.EducationCycleId);
                if (cycle != null) (from, to) = (cycle.GradeFrom, cycle.GradeTo);
                cycleName = cycle?.Name;
                specName = await _db.Specializations.AsNoTracking().Where(x => x.Id == t.SpecializationId).Select(x => x.Name).FirstOrDefaultAsync();
                profileName = await _db.Profiles.AsNoTracking().Where(x => x.Id == t.ProfileId).Select(x => x.Name).FirstOrDefaultAsync();
                regimeName = await _db.StudyRegimes.AsNoTracking().Where(x => x.Id == t.StudyRegimeId).Select(x => x.Name).FirstOrDefaultAsync();
            }

            // Areas where each subject is already used in the templates of the same scope (filter of "Add subject").
            var usage = await _db.CurriculumTemplateItems.AsNoTracking()
                .Where(i => i.InstitutionId == t.InstitutionId && i.CurriculumAreaId != null)
                .Select(i => new { i.StandardSubjectId, i.SubjectId, Area = i.CurriculumAreaId!.Value }).Distinct().ToListAsync();
            var standardSubjects = std.OfKind(StandardKind.Subject).ToList();
            IReadOnlyList<EditorSubject> subjects;
            var subjectActivities = new Dictionary<int, IReadOnlyList<int>>();
            if (global)
            {
                subjects = standardSubjects.Select(s => new EditorSubject(s.Id, s.Code, s.Name, s.ShortName, s.IsActive, s.Id,
                    usage.Where(u => u.StandardSubjectId == s.Id).Select(u => u.Area).Distinct().ToList())).ToList();
            }
            else
            {
                var own = await _db.Subjects.AsNoTracking().OrderBy(s => s.Name)
                    .Select(s => new { s.Id, s.Code, s.Name, s.Abbreviation, s.IsActive, s.StandardItemId }).ToListAsync();
                subjects = own.Select(s => new EditorSubject(s.Id, s.Code, s.Name, s.Abbreviation, s.IsActive, s.StandardItemId,
                    usage.Where(u => u.SubjectId == s.Id || s.StandardItemId != null && u.StandardSubjectId == s.StandardItemId)
                        .Select(u => u.Area).Distinct().ToList())).ToList();
                foreach (var g in (await _db.SubjectActivityTypes.AsNoTracking().Select(a => new { a.SubjectId, a.ActivityTypeId }).ToListAsync())
                             .GroupBy(a => a.SubjectId))
                    subjectActivities[g.Key] = g.Select(a => a.ActivityTypeId).ToList();
            }

            var versions = await _db.CurriculumTemplates.AsNoTracking().Where(x => x.InstitutionId == t.InstitutionId && x.Code == t.Code)
                .Select(x => new { x.VersionNumber, x.Status }).ToListAsync();
            var edit = p.CanEdit(t.InstitutionId);
            var draft = t.Status == CurriculumTemplateStatus.Draft;
            return ServiceResult<EditorView>.Ok(new EditorView
            {
                Info = new EditorInfo
                {
                    Id = t.Id, Code = t.Code, Name = t.Name, VersionNumber = t.VersionNumber, Status = t.Status, IsGlobal = global, IsOfficial = t.IsOfficial,
                    CycleName = cycleName, SpecializationName = specName, ProfileName = profileName, RegimeName = regimeName,
                    CycleFrom = from, CycleTo = to, SourceDocument = CurriculumTemplateService.SourceDocument(t), SourceUrl = t.SourceUrl
                },
                Document = doc,
                CanEdit = draft && edit,
                CanPublish = draft && p.CanPublishScope(t.InstitutionId),
                CanNewVersion = !draft && edit && versions.All(v => v.VersionNumber <= t.VersionNumber && v.Status != CurriculumTemplateStatus.Draft),
                Components = await _db.CurriculumComponents.AsNoTracking().OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name)
                    .Select(c => new EditorOption(c.Id, c.Code, c.Name, c.IsActive)).ToListAsync(),
                Areas = await _db.CurriculumAreas.AsNoTracking().OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name)
                    .Select(c => new EditorOption(c.Id, c.Code, c.Name, c.IsActive)).ToListAsync(),
                StandardSubjects = standardSubjects.Select(s => new EditorStandardSubject(s.Id, s.Code, s.Name, s.ShortName, s.IsActive)).ToList(),
                Subjects = subjects,
                ActivityTypes = global ? Array.Empty<EditorOption>()
                    : await _db.ActivityTypes.AsNoTracking().OrderBy(a => a.DisplayOrder).ThenBy(a => a.Name)
                        .Select(a => new EditorOption(a.Id, a.Code, a.Name, a.IsActive)).ToListAsync(),
                SubjectActivities = subjectActivities,
                GradeNames = Enumerable.Range(from, Math.Max(0, to - from + 1)).Select(g => (byte)g)
                    .Concat(doc.Grades).Distinct().OrderBy(g => g).ToDictionary(g => g, CurriculumTemplateService.GradeLabel)
            });
        }

        // ------------------------------------------------------------------ save

        public async Task<ServiceResult<EditorSaveResult>> SaveAsync(int templateId, EditorChanges changes)
        {
            var p = Permissions;
            var head = await _db.CurriculumTemplates.AsNoTracking().FirstOrDefaultAsync(x => x.Id == templateId);
            if (head == null || !CurriculumTemplateService.IsVisible(head, p, _tenant.InstitutionId)) return ServiceResult<EditorSaveResult>.NotFound();
            if (!p.CanEdit(head.InstitutionId)) return ServiceResult<EditorSaveResult>.Forbidden();
            if (head.Status != CurriculumTemplateStatus.Draft)
                return ServiceResult<EditorSaveResult>.Fail(ServiceErrorKind.Conflict,
                    head.Status == CurriculumTemplateStatus.Archived ? CurriculumMessages.ArchivedReadOnly : CurriculumMessages.NotDraft);

            var keyMap = new Dictionary<int, int>();
            var saved = await CurriculumTx.RunAsync(_db, head.InstitutionId, async () =>
            {
                _db.ChangeTracker.Clear();
                var t = await Full(true).FirstAsync(x => x.Id == templateId);
                if (t.Status != CurriculumTemplateStatus.Draft) return ServiceResult.Fail(ServiceErrorKind.Conflict, CurriculumMessages.NotDraft);
                if (string.IsNullOrEmpty(changes.RowVersion)) return InstitutionTx.Conflict();
                _db.Entry(t).Property(x => x.RowVersion).OriginalValue = Convert.FromBase64String(changes.RowVersion);
                var failure = await ApplyAsync(t, changes, keyMap);
                if (failure != null) return failure;
                t.UpdatedAt = DateTime.UtcNow;
                t.UpdatedByUserId = _tenant.UserId;
                t.ContentVerifiedAt = null; t.ContentVerifiedByUserId = null;
                if (t.SourceTemplateId != null && t.InstitutionId != null) t.IsModifiedFromSource = true;
                using (t.InstitutionId == null ? _db.BeginPlatformScope() : null) await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
            if (!saved.Succeeded) return ServiceResult<EditorSaveResult>.From(saved);

            _db.ChangeTracker.Clear();
            var reloaded = await LoadDocumentAsync(templateId);
            return ServiceResult<EditorSaveResult>.Ok(new EditorSaveResult { Document = reloaded.Value.Document, KeyMap = keyMap });
        }

        private sealed class SaveContext
        {
            public required CurriculumTemplate Template { get; init; }
            public required Dictionary<byte, CurriculumTemplateGrade> Grades { get; init; }
            public required HashSet<int> Components { get; init; }
            public required HashSet<int> Areas { get; init; }
            public required HashSet<int> ActivityTypes { get; init; }
            public required StandardLookup Standard { get; init; }
            public bool IsGlobal => Template.InstitutionId == null;
        }

        private async Task<ServiceResult?> ApplyAsync(CurriculumTemplate t, EditorChanges changes, Dictionary<int, int> keyMap)
        {
            var std = await StandardLookup.LoadAsync(_db);
            var allComponents = await _db.CurriculumComponents.AsNoTracking().Select(c => c.Id).ToListAsync();
            var allAreas = await _db.CurriculumAreas.AsNoTracking().Select(c => c.Id).ToListAsync();

            // Grades of the plan (hours and references of a removed grade are removed).
            if (changes.Grades != null)
            {
                var failure = await ApplyGradesAsync(t, changes.Grades, std);
                if (failure != null) return failure;
            }
            var ctx = new SaveContext
            {
                Template = t, Grades = t.Grades.ToDictionary(g => g.GradeNumber), Standard = std,
                Components = (changes.Components ?? t.Components.Select(c => c.CurriculumComponentId).ToList()).ToHashSet(),
                Areas = allAreas.ToHashSet(),
                ActivityTypes = (await _db.ActivityTypes.AsNoTracking().Select(a => a.Id).ToListAsync()).ToHashSet()
            };
            if (ctx.Components.Any(c => c != 0 && !allComponents.Contains(c))) return ServiceResult.Fail(ServiceErrorKind.Validation, ComponentUnknown);
            if ((changes.Areas ?? new List<int>()).Any(a => !ctx.Areas.Contains(a))) return ServiceResult.Fail(ServiceErrorKind.Validation, AreaUnknown);
            // Components used by the rows are always columns of the plan.
            foreach (var c in changes.Rows.SelectMany(r => r.Cells).Select(c => c.ComponentId)) ctx.Components.Add(c);

            var byRow = t.Items.GroupBy(i => i.RowNumber).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var key in changes.DeletedRows.Distinct())
            {
                if (!byRow.TryGetValue(key, out var items)) continue;
                foreach (var i in items) RemoveItem(t, i);
                byRow.Remove(key);
            }

            var nextRow = t.Items.Select(i => i.RowNumber).DefaultIfEmpty(0).Max();
            foreach (var row in changes.Rows)
            {
                List<CurriculumTemplateItem> items;
                if (row.Key <= 0)
                {
                    items = new List<CurriculumTemplateItem>();
                    keyMap[row.Key] = ++nextRow;
                }
                else if (!byRow.TryGetValue(row.Key, out items!)) return ServiceResult.Fail(ServiceErrorKind.Conflict, RowUnknown);
                var failure = await ApplyRowAsync(ctx, row, keyMap.TryGetValue(row.Key, out var n) ? n : row.Key, items);
                if (failure != null) return failure;
            }

            foreach (var pos in changes.Positions)
            {
                if (!byRow.TryGetValue(pos.Key, out var items)) continue;
                if (pos.AreaId != null && !ctx.Areas.Contains(pos.AreaId.Value)) return ServiceResult.Fail(ServiceErrorKind.Validation, AreaUnknown);
                foreach (var i in items)
                {
                    i.DisplayOrder = Math.Clamp(pos.Order, 0, CurriculumLimits.MaxDisplayOrder);
                    i.CurriculumAreaId = pos.AreaId;
                    Stamp(i);
                }
            }

            // Columns and areas of the plan, in order; the ones used by the rows are kept.
            var usedComponents = t.Items.Where(i => i.CurriculumComponentId != null).Select(i => i.CurriculumComponentId!.Value).Distinct().ToList();
            var components = (changes.Components ?? t.Components.OrderBy(c => c.DisplayOrder).Select(c => c.CurriculumComponentId).ToList())
                .Where(c => c != 0).Distinct().ToList();
            components.AddRange(usedComponents.Where(c => !components.Contains(c)).OrderBy(c => c));
            SyncOrdered(t.Components, components, c => c.CurriculumComponentId, (c, order) => c.DisplayOrder = order,
                id => new CurriculumTemplateComponent { InstitutionId = t.InstitutionId, CurriculumComponentId = id }, x => _db.CurriculumTemplateComponents.Remove(x));
            var usedAreas = t.Items.Where(i => i.CurriculumAreaId != null).Select(i => i.CurriculumAreaId!.Value).Distinct().ToList();
            var areas = (changes.Areas ?? t.Areas.OrderBy(a => a.DisplayOrder).Select(a => a.CurriculumAreaId).ToList()).Distinct().ToList();
            areas.AddRange(usedAreas.Where(a => !areas.Contains(a)).OrderBy(a => a));
            SyncOrdered(t.Areas, areas, a => a.CurriculumAreaId, (a, order) => a.DisplayOrder = order,
                id => new CurriculumTemplateArea { InstitutionId = t.InstitutionId, CurriculumAreaId = id }, x => _db.CurriculumTemplateAreas.Remove(x));

            if (changes.References != null)
            {
                var failure = ApplyReferences(ctx, changes.References);
                if (failure != null) return failure;
            }
            return null;
        }

        private static void SyncOrdered<T>(List<T> current, List<int> wanted, Func<T, int> id, Action<T, int> setOrder, Func<int, T> create, Action<T> remove)
        {
            foreach (var x in current.Where(x => !wanted.Contains(id(x))).ToList())
            {
                current.Remove(x);
                remove(x);
            }
            for (var i = 0; i < wanted.Count; i++)
            {
                var x = current.FirstOrDefault(c => id(c) == wanted[i]);
                if (x == null) current.Add(x = create(wanted[i]));
                setOrder(x, Math.Min((i + 1) * 10, CurriculumLimits.MaxDisplayOrder));
            }
        }

        private async Task<ServiceResult?> ApplyGradesAsync(CurriculumTemplate t, List<byte> wanted, StandardLookup std)
        {
            byte from, to;
            if (t.InstitutionId == null)
            {
                var cycle = std.Find(StandardKind.Cycle, t.EducationCycleCode);
                (from, to) = (cycle?.GradeFrom ?? 0, cycle?.GradeTo ?? 14);
            }
            else
            {
                var cycle = await _db.EducationCycles.AsNoTracking().FirstOrDefaultAsync(c => c.Id == t.EducationCycleId);
                (from, to) = (cycle?.GradeFrom ?? 0, cycle?.GradeTo ?? 14);
            }
            var grades = wanted.Distinct().ToList();
            if (grades.Count == 0) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.NoGrades);
            var outside = grades.FirstOrDefault(g => g < from || g > to, (byte)255);
            if (outside != 255) return ServiceResult.Fail(ServiceErrorKind.Validation, new ServiceMessage(CurriculumMessages.GradeOutsideCycle, outside, from, to));
            foreach (var g in t.Grades.Where(g => !grades.Contains(g.GradeNumber)).ToList())
            {
                foreach (var item in t.Items)
                foreach (var h in item.Hours.Where(h => h.CurriculumTemplateGradeId == g.Id).ToList())
                    RemoveHours(item, h);
                foreach (var r in t.ReferenceTotals.Where(r => r.CurriculumTemplateGradeId == g.Id).ToList())
                {
                    t.ReferenceTotals.Remove(r);
                    _db.CurriculumTemplateReferenceTotals.Remove(r);
                }
                t.Grades.Remove(g);
                _db.CurriculumTemplateGrades.Remove(g);
            }
            foreach (var g in grades.Where(g => t.Grades.All(x => x.GradeNumber != g)))
                t.Grades.Add(new CurriculumTemplateGrade { InstitutionId = t.InstitutionId, GradeNumber = g });
            // The order of the grades follows the order chosen (by default ascending).
            for (var i = 0; i < grades.Count; i++) t.Grades.First(g => g.GradeNumber == grades[i]).DisplayOrder = Math.Min((i + 1) * 10, CurriculumLimits.MaxDisplayOrder);
            return null;
        }

        private void Stamp(CurriculumTemplateItem i)
        {
            i.UpdatedAt = DateTime.UtcNow;
            i.UpdatedByUserId = _tenant.UserId;
        }

        private void RemoveItem(CurriculumTemplate t, CurriculumTemplateItem i)
        {
            foreach (var h in i.Hours.ToList()) RemoveHours(i, h);
            t.Items.Remove(i);
            _db.CurriculumTemplateItems.Remove(i);
        }

        private void RemoveHours(CurriculumTemplateItem item, CurriculumTemplateItemHours h)
        {
            foreach (var a in h.Activities.ToList()) _db.CurriculumTemplateActivityHours.Remove(a);
            h.Activities.Clear();
            item.Hours.Remove(h);
            _db.CurriculumTemplateItemHours.Remove(h);
        }

        private static bool ValidHours(decimal? v) => v == null || v >= 0 && v <= CurriculumLimits.MaxWeeklyHours;
        private static decimal? Round(decimal? v) => v == null ? null : decimal.Round(v.Value, 2);

        private async Task<ServiceResult?> ApplyRowAsync(SaveContext ctx, EditorRow row, int rowNumber, List<CurriculumTemplateItem> items)
        {
            var t = ctx.Template;
            // Subject of the row: standard subjects only in a global template; an own subject keeps its standard association.
            int? standardId = row.StandardSubjectId, subjectId = null;
            if (standardId != null && !(ctx.Standard.ById.TryGetValue(standardId.Value, out var s) && s.Kind == StandardKind.Subject))
                return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.SubjectNotStandard);
            if (row.SubjectId != null)
            {
                if (ctx.IsGlobal) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.SubjectNotStandard);
                var own = await _db.Subjects.AsNoTracking().Where(x => x.Id == row.SubjectId).Select(x => new { x.Id, x.StandardItemId }).FirstOrDefaultAsync();
                if (own == null) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.LocalInvalid);
                subjectId = own.Id;
                var previous = items.FirstOrDefault();
                standardId = previous != null && previous.SubjectId == own.Id && previous.StandardSubjectId != null ? previous.StandardSubjectId
                    : own.StandardItemId ?? standardId;
            }
            var label = CurriculumText.Trim(row.Label);
            var position = CurriculumText.Code(row.PositionCode);
            if (position != null && !CurriculumPositions.All.Contains(position)) return ServiceResult.Fail(ServiceErrorKind.Validation, PositionUnknown);
            if (standardId == null && subjectId == null && label == null) return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.SubjectRequired);
            var name = label ?? (subjectId != null ? await _db.Subjects.AsNoTracking().Where(x => x.Id == subjectId).Select(x => x.Name).FirstAsync()
                : ctx.Standard.ById[standardId!.Value].Name);
            var notes = CurriculumText.Trim(row.Notes);
            if (label?.Length > CurriculumLimits.Label || notes?.Length > CurriculumLimits.ItemNotes)
                return ServiceResult.Fail(ServiceErrorKind.Validation, new ServiceMessage(TextTooLong, name));
            if (row.AreaId != null && !ctx.Areas.Contains(row.AreaId.Value)) return ServiceResult.Fail(ServiceErrorKind.Validation, AreaUnknown);
            if (row.ActivityTypeId != null && !ctx.ActivityTypes.Contains(row.ActivityTypeId.Value))
                return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.ActivityInvalid);

            // Cells: checked, then grouped by component (one line per component).
            var cells = new List<EditorCell>();
            var seen = new HashSet<(int, byte)>();
            foreach (var c in row.Cells)
            {
                var grade = CurriculumTemplateService.GradeLabel(c.Grade);
                if (!ctx.Grades.ContainsKey(c.Grade)) return ServiceResult.Fail(ServiceErrorKind.Validation, new ServiceMessage(GradeUnknown, name, grade));
                if (!seen.Add((c.ComponentId, c.Grade))) return ServiceResult.Fail(ServiceErrorKind.Validation, new ServiceMessage(CellDuplicate, name, grade));
                if (c.NotApplicable)
                {
                    c.Weekly = c.Min = c.Max = null;
                    c.Annual = null;
                    c.Activities.Clear();
                }
                c.Weekly = Round(c.Weekly);
                c.Min = Round(c.Min);
                c.Max = Round(c.Max);
                if (!Enum.IsDefined(c.Kind) || !ValidHours(c.Weekly) || !ValidHours(c.Min) || !ValidHours(c.Max)
                    || c.Annual is < 0 or > CurriculumLimits.MaxAnnualHours || c.Min > c.Max
                    || c.Weekly != null && (c.Weekly < c.Min || c.Weekly > c.Max)
                    || c.Activities.Any(a => !ValidHours(a.Weekly)) || c.Requirement != null && !Enum.IsDefined(c.Requirement.Value))
                    return ServiceResult.Fail(ServiceErrorKind.Validation, new ServiceMessage(CellInvalid, name, grade));
                if (CurriculumText.Trim(c.Notes)?.Length > CurriculumLimits.CellNotes || CurriculumText.Trim(c.MethodNotes)?.Length > CurriculumLimits.MethodNotes)
                    return ServiceResult.Fail(ServiceErrorKind.Validation, new ServiceMessage(TextTooLong, name));
                if (c.Activities.Count > 0)
                {
                    if (ctx.IsGlobal) return ServiceResult.Fail(ServiceErrorKind.Validation, ActivitiesGlobal);
                    if (c.Activities.Any(a => !ctx.ActivityTypes.Contains(a.ActivityTypeId))
                        || c.Activities.Select(a => a.ActivityTypeId).Distinct().Count() != c.Activities.Count)
                        return ServiceResult.Fail(ServiceErrorKind.Validation, CurriculumMessages.ActivityInvalid);
                }
                // An empty cell (no value, applicable) is not stored; an explicit 0 is.
                var empty = !c.NotApplicable && c.Weekly == null && c.Min == null && c.Max == null && c.Annual == null;
                if (!empty) cells.Add(c);
            }

            var wantedComponents = cells.Select(c => c.ComponentId).Distinct().ToList();
            if (wantedComponents.Count == 0)
            {
                // A row without hours keeps one line (e.g. just added): its current component, or the first column.
                var keep = items.FirstOrDefault()?.CurriculumComponentId ?? ctx.Components.Where(c => c != 0).Cast<int?>().FirstOrDefault() ?? 0;
                wantedComponents.Add(keep);
            }
            foreach (var c in wantedComponents.Where(c => c != 0 && !ctx.Components.Contains(c))) ctx.Components.Add(c);

            var teacherGroup = items.Select(i => i.TeacherGroupCode).FirstOrDefault(c => c != null);
            foreach (var item in items.Where(i => !wantedComponents.Contains(i.CurriculumComponentId ?? 0)).ToList())
            {
                RemoveItem(t, item);
                items.Remove(item);
            }
            foreach (var compId in wantedComponents)
            {
                var item = items.FirstOrDefault(i => (i.CurriculumComponentId ?? 0) == compId);
                if (item == null)
                {
                    item = new CurriculumTemplateItem
                    {
                        CurriculumTemplateId = t.Id, InstitutionId = t.InstitutionId, RowNumber = rowNumber,
                        CurriculumComponentId = compId == 0 ? null : compId, CreatedAt = DateTime.UtcNow, CreatedByUserId = _tenant.UserId,
                        // A new line of an existing row keeps the teacher group of the row (not edited in the editor).
                        TeacherGroupCode = teacherGroup
                    };
                    t.Items.Add(item);
                    items.Add(item);
                }
                else Stamp(item);
                item.StandardSubjectId = standardId;
                item.SubjectId = subjectId;
                item.Label = label;
                item.PositionCode = position;
                item.ActivityTypeId = row.ActivityTypeId;
                item.CurriculumAreaId = row.AreaId;
                item.Requirement = row.Requirement == CurriculumRequirement.Optional ? CurriculumRequirement.Optional : CurriculumRequirement.Mandatory;
                item.Notes = notes;
                item.DisplayOrder = Math.Clamp(row.Order, 0, CurriculumLimits.MaxDisplayOrder);

                var mine = cells.Where(c => c.ComponentId == compId).ToDictionary(c => c.Grade);
                foreach (var h in item.Hours.ToList())
                {
                    var g = ctx.Grades.Values.FirstOrDefault(x => x.Id == h.CurriculumTemplateGradeId);
                    if (g == null || !mine.ContainsKey(g.GradeNumber)) RemoveHours(item, h);
                }
                foreach (var (gradeNumber, c) in mine)
                {
                    var grade = ctx.Grades[gradeNumber];
                    var h = grade.Id == 0 ? null : item.Hours.FirstOrDefault(x => x.CurriculumTemplateGradeId == grade.Id);
                    if (h == null)
                    {
                        h = new CurriculumTemplateItemHours { CurriculumTemplateId = t.Id, InstitutionId = t.InstitutionId, Grade = grade, Item = item };
                        item.Hours.Add(h);
                    }
                    h.ValueKind = c.Kind;
                    h.IsNotApplicable = c.NotApplicable;
                    h.WeeklyHours = c.Weekly;
                    h.MinWeeklyHours = c.Min;
                    h.MaxWeeklyHours = c.Max;
                    h.AnnualHours = c.Annual;
                    h.Requirement = c.Requirement == item.Requirement ? null : c.Requirement;
                    h.Notes = CurriculumText.Trim(c.Notes);
                    h.MethodNotes = CurriculumText.Trim(c.MethodNotes);
                    foreach (var a in h.Activities.Where(a => c.Activities.All(x => x.ActivityTypeId != a.ActivityTypeId)).ToList())
                    {
                        h.Activities.Remove(a);
                        _db.CurriculumTemplateActivityHours.Remove(a);
                    }
                    foreach (var a in c.Activities)
                    {
                        var existing = h.Activities.FirstOrDefault(x => x.ActivityTypeId == a.ActivityTypeId);
                        if (existing == null)
                            h.Activities.Add(existing = new CurriculumTemplateActivityHours
                            {
                                CurriculumTemplateId = t.Id, InstitutionId = t.InstitutionId, ActivityTypeId = a.ActivityTypeId, Hours = h
                            });
                        existing.WeeklyHours = decimal.Round(a.Weekly, 2);
                    }
                }
            }
            return null;
        }

        private ServiceResult? ApplyReferences(SaveContext ctx, List<EditorReference> references)
        {
            var t = ctx.Template;
            var wanted = new Dictionary<(byte, int?, int?), EditorReference>();
            foreach (var r in references)
            {
                var label = CurriculumTemplateService.GradeLabel(r.Grade);
                var weekly = Round(r.Weekly);
                var min = Round(r.Min);
                var max = Round(r.Max);
                var empty = weekly == null && min == null && max == null;
                if (empty) continue;
                if (!ctx.Grades.ContainsKey(r.Grade)
                    || r.ComponentId != null && r.ComponentId != 0 && !ctx.Components.Contains(r.ComponentId.Value)
                    || r.AreaId != null && !ctx.Areas.Contains(r.AreaId.Value)
                    || !ValidHours(weekly) || !ValidHours(min) || !ValidHours(max) || min > max
                    || CurriculumText.Trim(r.Notes)?.Length > CurriculumLimits.CellNotes
                    || !wanted.TryAdd((r.Grade, r.ComponentId == 0 ? null : r.ComponentId, r.AreaId), r))
                    return ServiceResult.Fail(ServiceErrorKind.Validation, new ServiceMessage(ReferenceInvalid, label));
                // A reference of the column "without component" is kept as the total of the grade.
                r.Weekly = weekly;
                r.Min = min;
                r.Max = max;
            }
            foreach (var r in t.ReferenceTotals.ToList())
            {
                var grade = ctx.Grades.Values.FirstOrDefault(g => g.Id == r.CurriculumTemplateGradeId);
                if (grade != null && wanted.ContainsKey((grade.GradeNumber, r.CurriculumComponentId, r.CurriculumAreaId))) continue;
                t.ReferenceTotals.Remove(r);
                _db.CurriculumTemplateReferenceTotals.Remove(r);
            }
            foreach (var ((gradeNumber, componentId, areaId), r) in wanted)
            {
                var grade = ctx.Grades[gradeNumber];
                var row = grade.Id == 0 ? null : t.ReferenceTotals.FirstOrDefault(x => x.CurriculumTemplateGradeId == grade.Id
                    && x.CurriculumComponentId == componentId && x.CurriculumAreaId == areaId);
                if (row == null)
                {
                    row = new CurriculumTemplateReferenceTotal
                    {
                        CurriculumTemplateId = t.Id, InstitutionId = t.InstitutionId, Grade = grade, CurriculumComponentId = componentId, CurriculumAreaId = areaId
                    };
                    t.ReferenceTotals.Add(row);
                }
                row.WeeklyHours = r.Weekly;
                row.MinWeeklyHours = r.Min;
                row.MaxWeeklyHours = r.Max;
                row.Notes = CurriculumText.Trim(r.Notes);
            }
            return null;
        }
    }
}
