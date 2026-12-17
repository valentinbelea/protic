using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Data.Configurations.Curriculum;
using DocumentPortal.Models.Curriculum;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Curriculum
{
    public enum IssueSeverity
    {
        Error = 1,
        Warning = 2,
        Info = 3
    }

    /// <summary>A finding of the check, with the place of the matrix it refers to (row, grade, component, area).</summary>
    public sealed record CurriculumIssue(IssueSeverity Severity, string Key, object[] Args,
        int? RowKey = null, byte? Grade = null, int? ComponentId = null, int? AreaId = null);

    /// <summary>Messages (localization keys) of the plan check.</summary>
    public static class CurriculumIssues
    {
        public const string NoRows = "The plan has no subjects.";
        public const string GradeNoSubjects = "Grade {0} has no subject with hours.";
        public const string RowNoHours = "{0} has no hours.";
        public const string RowNoSubject = "A row has neither a subject nor a label.";
        public const string GradeNotInPlan = "{0}: grade {1} is not among the grades of the plan.";
        public const string Negative = "{0}, grade {1}: negative values are not allowed.";
        public const string AboveLimit = "{0}, grade {1}: at most 60 weekly hours and 2000 annual hours.";
        public const string MinAboveMax = "{0}, grade {1}: the minimum is greater than the maximum.";
        public const string ValueMissing = "{0}, grade {1}: the value required by the type of the cell is missing.";
        public const string ComponentNotInPlan = "{0}: the component {1} is not among the components of the plan.";
        public const string ComponentInactive = "{0}: the component {1} is inactive.";
        public const string MappingMissing = "{0}: the standard subject is not associated with a subject of the institution.";
        public const string SubjectNotMapped = "{0}: the subject of the institution is not associated with a standard subject.";
        public const string SubjectInactive = "{0}: the subject is inactive.";
        public const string Duplicate = "{0} appears {1} times in the same area.";
        public const string DuplicateJustified = "{0} appears {1} times in the same area (explained in the notes).";
        public const string ActivitiesInGlobal = "{0}: a global template does not distribute the hours on activity types.";
        public const string ActivitiesOnNonFixed = "{0}, grade {1}: only a fixed weekly value can be distributed on activities.";
        public const string ActivitiesExceed = "{0}, grade {1}: the activities add up to {2} hours, more than the {3} hours of the subject.";
        public const string ActivitiesIncomplete = "{0}, grade {1}: {2} of {3} hours are distributed on activities.";
        public const string ActivityNotOfSubject = "{0}: the activity type {1} is not defined for the subject.";
        public const string FixedWithInterval = "{0}, grade {1}: a fixed value also has interval limits.";
        public const string RangeWithWeekly = "{0}, grade {1}: an interval also has a fixed weekly value.";
        public const string AnnualWithWeekly = "{0}, grade {1}: an annual volume also has weekly hours.";
        public const string FixedAndAnnual = "{0}, grade {1}: weekly and annual hours are both given; they are not converted into each other.";
        public const string ReferenceIncomplete = "{0}: {1} hours entered, {2} in the reference (difference {3}).";
        public const string ReferenceExceeded = "{0}: {1} hours entered, more than the {2} of the reference (difference +{3}).";
        public const string EmptyArea = "The area {0} has no subjects.";
        public const string Header = "Header: {0}";
    }

    public sealed class CurriculumCheck
    {
        public IReadOnlyList<CurriculumIssue> Issues { get; init; } = Array.Empty<CurriculumIssue>();
        public int Errors => Issues.Count(i => i.Severity == IssueSeverity.Error);
        public int Warnings => Issues.Count(i => i.Severity == IssueSeverity.Warning);
        public int Infos => Issues.Count(i => i.Severity == IssueSeverity.Info);
    }

    /// <summary>
    /// Structural and arithmetic check of a plan (saved, or the unsaved state of the editor). Errors block publishing;
    /// warnings and information do not. It does not certify the legal conformity of the plan.
    /// </summary>
    public interface ICurriculumValidationService
    {
        /// <summary>Checks a template: its saved content, or <paramref name="unsaved"/> when given (header always saved).</summary>
        Task<ServiceResult<CurriculumCheck>> CheckAsync(int templateId, EditorDocument? unsaved = null);
    }

    public sealed class CurriculumValidationContext
    {
        public bool IsGlobal { get; init; }
        public IReadOnlyDictionary<int, StandardNomenclatureItem> StandardSubjects { get; init; } = new Dictionary<int, StandardNomenclatureItem>();
        public IReadOnlyDictionary<int, (string Name, int? StandardItemId, bool IsActive)> Subjects { get; init; } =
            new Dictionary<int, (string, int?, bool)>();
        public IReadOnlyDictionary<int, CurriculumComponent> Components { get; init; } = new Dictionary<int, CurriculumComponent>();
        public IReadOnlyDictionary<int, string> Areas { get; init; } = new Dictionary<int, string>();
        public IReadOnlyDictionary<int, string> ActivityTypes { get; init; } = new Dictionary<int, string>();
        /// <summary>Activity types defined for each subject of the institution (stage 2.4).</summary>
        public IReadOnlyDictionary<int, HashSet<int>> SubjectActivities { get; init; } = new Dictionary<int, HashSet<int>>();
        public IReadOnlyList<ServiceMessage> HeaderProblems { get; init; } = Array.Empty<ServiceMessage>();
    }

    public class CurriculumValidationService : ICurriculumValidationService
    {
        private readonly ApplicationDbContext _db;
        private readonly ICurriculumEditorService _editor;

        public CurriculumValidationService(ApplicationDbContext db, ICurriculumEditorService editor)
        {
            _db = db;
            _editor = editor;
        }

        public async Task<ServiceResult<CurriculumCheck>> CheckAsync(int templateId, EditorDocument? unsaved = null)
        {
            var loaded = await _editor.LoadDocumentAsync(templateId);
            if (!loaded.Succeeded) return ServiceResult<CurriculumCheck>.From(loaded);
            var (template, saved) = loaded.Value;
            var context = await ContextAsync(template);
            var document = unsaved ?? saved;
            var check = Check(document, context);
            // A global draft eligible for the same classes as a published template of another family: the choice becomes ambiguous.
            if (template.InstitutionId == null && template.Status == CurriculumTemplateStatus.Draft
                && await CurriculumTemplateService.FindOverlapAsync(_db, template, document.Grades) is { } other)
                check = new CurriculumCheck
                {
                    Issues = check.Issues.Append(new CurriculumIssue(IssueSeverity.Warning, CurriculumMessages.EligibleOverlap, new object[] { other.Code, other.VersionNumber })).ToList()
                };
            return ServiceResult<CurriculumCheck>.Ok(check);
        }

        internal async Task<CurriculumValidationContext> ContextAsync(CurriculumTemplate template)
        {
            var std = await StandardLookup.LoadAsync(_db);
            var global = template.InstitutionId == null;
            var subjectActivities = new Dictionary<int, HashSet<int>>();
            var subjects = new Dictionary<int, (string, int?, bool)>();
            if (!global)
            {
                foreach (var s in await _db.Subjects.AsNoTracking().Select(s => new { s.Id, s.Name, s.StandardItemId, s.IsActive }).ToListAsync())
                    subjects[s.Id] = (s.Name, s.StandardItemId, s.IsActive);
                foreach (var a in await _db.SubjectActivityTypes.AsNoTracking().Select(a => new { a.SubjectId, a.ActivityTypeId }).ToListAsync())
                {
                    if (!subjectActivities.TryGetValue(a.SubjectId, out var set)) subjectActivities[a.SubjectId] = set = new HashSet<int>();
                    set.Add(a.ActivityTypeId);
                }
            }
            return new CurriculumValidationContext
            {
                IsGlobal = global,
                StandardSubjects = std.OfKind(StandardKind.Subject).ToDictionary(s => s.Id),
                Subjects = subjects,
                Components = await _db.CurriculumComponents.AsNoTracking().ToDictionaryAsync(c => c.Id),
                Areas = await _db.CurriculumAreas.AsNoTracking().ToDictionaryAsync(a => a.Id, a => a.Name),
                ActivityTypes = await _db.ActivityTypes.AsNoTracking().ToDictionaryAsync(a => a.Id, a => a.Name),
                SubjectActivities = subjectActivities,
                // The checks of the header (cycle, standard codes, hierarchy, years); the content is checked below.
                HeaderProblems = CurriculumTemplateService.Validate(template, std, null)
                    .Where(m => m.Key is not (CurriculumMessages.NoItems or CurriculumMessages.ItemWithoutHours
                        or CurriculumMessages.GradeWithoutHours or CurriculumMessages.NoGrades or CurriculumMessages.SubjectNotStandard))
                    // Inactive subjects are checked on the content (saved or not), below.
                    .Where(m => !(m.Key == CurriculumMessages.InactiveStandard && m.Args.Length == 1
                                  && std.OfKind(StandardKind.Subject).Any(x => x.Name == (string)m.Args[0])))
                    .ToList()
            };
        }

        /// <summary>Name of a row in the messages: own subject, standard subject or label.</summary>
        public static string RowName(EditorRow r, CurriculumValidationContext c) =>
            r.SubjectId != null && c.Subjects.TryGetValue(r.SubjectId.Value, out var s) ? s.Name
            : r.StandardSubjectId != null && c.StandardSubjects.TryGetValue(r.StandardSubjectId.Value, out var std) ? std.Name
            : r.Label ?? "?";

        public static CurriculumCheck Check(EditorDocument d, CurriculumValidationContext c)
        {
            var issues = new List<CurriculumIssue>();
            void Add(IssueSeverity sev, string key, int? row = null, byte? grade = null, int? comp = null, int? area = null, params object[] args) =>
                issues.Add(new CurriculumIssue(sev, key, args, row, grade, comp, area));
            string G(byte g) => CurriculumTemplateService.GradeLabel(g);
            string H(decimal v) => CurriculumText.Hours(v);

            foreach (var p in c.HeaderProblems) issues.Add(new CurriculumIssue(IssueSeverity.Error, p.Key, p.Args));
            if (d.Grades.Count == 0) Add(IssueSeverity.Error, CurriculumMessages.NoGrades);
            if (d.Rows.Count == 0) Add(IssueSeverity.Error, CurriculumIssues.NoRows);
            var grades = d.Grades.ToHashSet();
            var components = d.Components.ToHashSet();

            foreach (var r in d.Rows)
            {
                var name = RowName(r, c);
                if (r.StandardSubjectId == null && r.SubjectId == null && string.IsNullOrWhiteSpace(r.Label))
                    Add(IssueSeverity.Error, CurriculumIssues.RowNoSubject, r.Key);
                if (!r.Cells.Any(CurriculumMatrix.HasHours) && !r.Cells.Any(x => !x.NotApplicable && (x.Weekly == 0 || x.Max == 0 || x.Annual == 0)))
                    Add(IssueSeverity.Error, CurriculumIssues.RowNoHours, r.Key, args: name);

                // Subjects and their associations.
                if (c.IsGlobal)
                {
                    // As in stage 4.1.1, a global template is not published with inactive standard subjects or own subjects.
                    if (r.StandardSubjectId != null && c.StandardSubjects.TryGetValue(r.StandardSubjectId.Value, out var std) && !std.IsActive)
                        Add(IssueSeverity.Error, CurriculumMessages.InactiveStandard, r.Key, args: std.Name);
                    if (r.SubjectId != null) Add(IssueSeverity.Error, CurriculumMessages.SubjectNotStandard, r.Key);
                }
                else
                {
                    if (r.SubjectId == null && r.StandardSubjectId != null && string.IsNullOrEmpty(r.PositionCode))
                        Add(IssueSeverity.Error, CurriculumIssues.MappingMissing, r.Key, args: name);
                    if (r.SubjectId != null && c.Subjects.TryGetValue(r.SubjectId.Value, out var own))
                    {
                        if (own.StandardItemId == null) Add(IssueSeverity.Info, CurriculumIssues.SubjectNotMapped, r.Key, args: name);
                        if (!own.IsActive) Add(IssueSeverity.Warning, CurriculumIssues.SubjectInactive, r.Key, args: name);
                    }
                }

                foreach (var compId in r.Cells.Select(x => x.ComponentId).Distinct())
                {
                    var compName = compId != 0 && c.Components.TryGetValue(compId, out var comp) ? comp.Code : "—";
                    if (!components.Contains(compId)) Add(IssueSeverity.Error, CurriculumIssues.ComponentNotInPlan, r.Key, comp: compId, args: new object[] { name, compName });
                    else if (compId != 0 && c.Components.TryGetValue(compId, out var cc) && !cc.IsActive)
                        Add(IssueSeverity.Warning, CurriculumIssues.ComponentInactive, r.Key, comp: compId, args: new object[] { name, compName });
                }

                foreach (var x in r.Cells)
                {
                    object[] at = { name, G(x.Grade) };
                    if (!grades.Contains(x.Grade)) { Add(IssueSeverity.Error, CurriculumIssues.GradeNotInPlan, r.Key, x.Grade, x.ComponentId, args: at); continue; }
                    if (x.NotApplicable) continue;
                    if (x.Weekly < 0 || x.Min < 0 || x.Max < 0 || x.Annual < 0 || x.Activities.Any(a => a.Weekly < 0))
                        Add(IssueSeverity.Error, CurriculumIssues.Negative, r.Key, x.Grade, x.ComponentId, args: at);
                    var max = CurriculumLimits.MaxWeeklyHours;
                    if (x.Weekly > max || x.Min > max || x.Max > max || x.Annual > CurriculumLimits.MaxAnnualHours)
                        Add(IssueSeverity.Error, CurriculumIssues.AboveLimit, r.Key, x.Grade, x.ComponentId, args: at);
                    if (x.Min != null && x.Max != null && x.Min > x.Max)
                        Add(IssueSeverity.Error, CurriculumIssues.MinAboveMax, r.Key, x.Grade, x.ComponentId, args: at);
                    switch (x.Kind)
                    {
                        case CurriculumValueKind.Fixed:
                            if (x.Weekly == null) Add(IssueSeverity.Error, CurriculumIssues.ValueMissing, r.Key, x.Grade, x.ComponentId, args: at);
                            if (x.Min != null || x.Max != null) Add(IssueSeverity.Warning, CurriculumIssues.FixedWithInterval, r.Key, x.Grade, x.ComponentId, args: at);
                            if (x.Weekly != null && x.Annual != null) Add(IssueSeverity.Info, CurriculumIssues.FixedAndAnnual, r.Key, x.Grade, x.ComponentId, args: at);
                            break;
                        case CurriculumValueKind.Range:
                            if (x.Min == null || x.Max == null) Add(IssueSeverity.Error, CurriculumIssues.ValueMissing, r.Key, x.Grade, x.ComponentId, args: at);
                            if (x.Weekly != null) Add(IssueSeverity.Warning, CurriculumIssues.RangeWithWeekly, r.Key, x.Grade, x.ComponentId, args: at);
                            break;
                        default:
                            if (x.Annual == null) Add(IssueSeverity.Error, CurriculumIssues.ValueMissing, r.Key, x.Grade, x.ComponentId, args: at);
                            if (x.Weekly != null || x.Min != null || x.Max != null)
                                Add(IssueSeverity.Warning, CurriculumIssues.AnnualWithWeekly, r.Key, x.Grade, x.ComponentId, args: at);
                            break;
                    }

                    // Distribution on activity types.
                    if (x.Activities.Count == 0) continue;
                    if (c.IsGlobal) { Add(IssueSeverity.Error, CurriculumIssues.ActivitiesInGlobal, r.Key, x.Grade, x.ComponentId, args: name); continue; }
                    if (x.Kind != CurriculumValueKind.Fixed || x.Weekly == null)
                    {
                        Add(IssueSeverity.Error, CurriculumIssues.ActivitiesOnNonFixed, r.Key, x.Grade, x.ComponentId, args: at);
                        continue;
                    }
                    var sum = x.Activities.Sum(a => a.Weekly);
                    if (sum > x.Weekly)
                        Add(IssueSeverity.Error, CurriculumIssues.ActivitiesExceed, r.Key, x.Grade, x.ComponentId, args: new object[] { name, G(x.Grade), H(sum), H(x.Weekly.Value) });
                    else if (sum < x.Weekly)
                        Add(IssueSeverity.Warning, CurriculumIssues.ActivitiesIncomplete, r.Key, x.Grade, x.ComponentId, args: new object[] { name, G(x.Grade), H(sum), H(x.Weekly.Value) });
                }

                if (!c.IsGlobal && r.SubjectId != null)
                {
                    var defined = c.SubjectActivities.GetValueOrDefault(r.SubjectId.Value);
                    foreach (var a in r.Cells.SelectMany(x => x.Activities).Select(a => a.ActivityTypeId).Distinct())
                        if (defined == null || !defined.Contains(a))
                            Add(IssueSeverity.Warning, CurriculumIssues.ActivityNotOfSubject, r.Key,
                                args: new object[] { name, c.ActivityTypes.GetValueOrDefault(a) ?? a.ToString() });
                }
            }

            // Duplicates: the same subject (or label) more than once in an area, for the same activity type.
            foreach (var group in d.Rows.GroupBy(r => (r.AreaId, r.SubjectId, r.SubjectId == null ? r.StandardSubjectId : null,
                         r.SubjectId == null && r.StandardSubjectId == null ? CurriculumText.NormalizeName(r.Label) : null, r.ActivityTypeId)).Where(g => g.Count() > 1))
            {
                var first = group.First();
                var justified = group.Count(r => !string.IsNullOrWhiteSpace(r.Notes)) >= group.Count() - 1;
                Add(justified ? IssueSeverity.Info : IssueSeverity.Warning, justified ? CurriculumIssues.DuplicateJustified : CurriculumIssues.Duplicate,
                    group.Skip(1).First().Key, area: first.AreaId, args: new object[] { RowName(first, c), group.Count() });
            }

            // Grades without subjects.
            if (d.Rows.Count > 0)
                foreach (var g in d.Grades.Where(g => !d.Rows.Any(r => r.Cells.Any(x => x.Grade == g && CurriculumMatrix.HasHours(x)))))
                    Add(IssueSeverity.Error, CurriculumIssues.GradeNoSubjects, grade: g, args: G(g));

            foreach (var a in d.Areas.Where(a => d.Rows.All(r => r.AreaId != a)))
                Add(IssueSeverity.Info, CurriculumIssues.EmptyArea, area: a, args: c.Areas.GetValueOrDefault(a) ?? "?");

            // Reference totals.
            foreach (var r in d.References.Where(r => grades.Contains(r.Grade)))
            {
                var total = CurriculumMatrix.ForReference(d, r);
                var cmp = CurriculumMatrix.Compare(total, r);
                if (cmp == null || cmp.Status == ReferenceStatus.Ok) continue;
                var scope = r.AreaId != null
                    ? $"{c.Areas.GetValueOrDefault(r.AreaId.Value)}{(r.ComponentId is > 0 ? " · " + c.Components.GetValueOrDefault(r.ComponentId.Value)?.Code : "")}, {G(r.Grade)}"
                    : r.ComponentId != null ? $"{(r.ComponentId == 0 ? "—" : c.Components.GetValueOrDefault(r.ComponentId.Value)?.Code)}, {G(r.Grade)}"
                    : G(r.Grade);
                var entered = total.IsFixed ? H(total.Min) : $"{H(total.Min)}–{H(total.Max)}";
                var reference = r.Weekly != null ? H(r.Weekly.Value) : $"{H(r.Min ?? r.Max ?? 0)}–{H(r.Max ?? r.Min ?? 0)}";
                if (cmp.Status == ReferenceStatus.Exceeded)
                    Add(IssueSeverity.Warning, CurriculumIssues.ReferenceExceeded, grade: r.Grade, comp: r.ComponentId, area: r.AreaId,
                        args: new object[] { scope, entered, reference, H(Math.Max(cmp.DiffMin, cmp.DiffMax)) });
                else
                    Add(IssueSeverity.Warning, CurriculumIssues.ReferenceIncomplete, grade: r.Grade, comp: r.ComponentId, area: r.AreaId,
                        args: new object[] { scope, entered, reference, H(Math.Min(cmp.DiffMin, cmp.DiffMax)) });
            }

            return new CurriculumCheck { Issues = issues.OrderBy(i => i.Severity).ToList() };
        }
    }
}
