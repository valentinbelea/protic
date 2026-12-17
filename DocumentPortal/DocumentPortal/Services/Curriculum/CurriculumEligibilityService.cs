using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.Curriculum;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Curriculum
{
    /// <summary>
    /// What a template is checked against: a school year (its start year, 2026 = 2026–2027), a grade and the
    /// characteristics of a class, all as standard codes. CohortYear overrides the estimated generation
    /// (e.g. a student group that repeated or entered the cycle later).
    /// </summary>
    public sealed record EligibilityQuery
    {
        public int SchoolYearStartYear { get; init; }
        public byte GradeNumber { get; init; }
        public int? CohortYear { get; init; }
        public string? CycleCode { get; init; }
        public string? TrackCode { get; init; }
        public string? ProfileCode { get; init; }
        public string? SpecializationCode { get; init; }
        public string? StudyRegimeCode { get; init; }
        public string? EducationFormCode { get; init; }
        public string? TeachingLanguageCode { get; init; }
        /// <summary>Drafts and archived versions are evaluated too (preview); by default only published ones are eligible.</summary>
        public bool IncludeUnpublished { get; init; }
    }

    /// <summary>The characteristics of a template used by the evaluation (from an entity or a definition).</summary>
    public sealed record EligibilityTemplate(
        CurriculumTemplateStatus Status, string? CycleCode, string? TrackCode, string? ProfileCode, string? SpecializationCode,
        string? StudyRegimeCode, string? EducationFormCode, string? TeachingLanguageCode, byte EntryGradeNumber,
        IReadOnlyCollection<byte> Grades, short? FromCohort, short? ToCohort, short? EffectiveFrom, short? EffectiveTo)
    {
        public static EligibilityTemplate Of(CurriculumTemplate t) => new(t.Status, t.EducationCycleCode, t.EducationTrackCode,
            t.ProfileCode, t.SpecializationCode, t.StudyRegimeCode, t.EducationFormCode, t.TeachingLanguageCode, t.EntryGradeNumber,
            t.Grades.Select(g => g.GradeNumber).ToList(), t.ApplicableFromCohortYear, t.ApplicableToCohortYear,
            t.EffectiveFromSchoolYear, t.EffectiveToSchoolYear);
    }

    /// <summary>Reasons a template does not apply (localization keys).</summary>
    public static class EligibilityReasons
    {
        public const string NotPublished = "The template is not published.";
        public const string GradeNotIncluded = "The grade is not included in the template.";
        public const string CohortOutside = "The template does not apply to this generation.";
        public const string SchoolYearOutside = "The template is not valid in this school year.";
        public const string CycleMismatch = "Different education cycle.";
        public const string TrackMismatch = "Different track.";
        public const string ProfileMismatch = "Different profile.";
        public const string SpecializationMismatch = "Different specialization.";
        public const string RegimeMismatch = "Different study regime.";
        public const string FormMismatch = "Different form of education.";
        public const string LanguageMismatch = "Different teaching language.";
    }

    public sealed record EligibilityResult(bool IsEligible, int CohortYear, IReadOnlyList<string> Reasons);

    public sealed record EligibleTemplate(int Id, int? InstitutionId, string Code, string Name, int VersionNumber, EligibilityResult Result);

    public interface ICurriculumTemplateEligibilityService
    {
        /// <summary>
        /// Estimated generation: the start year of the school year in which the class was in the entry grade,
        /// CohortYear = SchoolYearStartYear − (GradeNumber − EntryGradeNumber), unless the query gives it explicitly.
        /// </summary>
        int CohortOf(EligibilityQuery query, byte entryGradeNumber);

        /// <summary>
        /// Compatibility of a template with the query. A characteristic left empty in the template (track, profile,
        /// specialization, regime, language) means "any"; one set in the template must be equal in the query.
        /// The generation is compared with the cohort interval of the template, the school year with its calendar validity;
        /// nothing about a particular order or year is built in.
        /// </summary>
        EligibilityResult Evaluate(EligibilityTemplate template, EligibilityQuery query);

        /// <summary>Visible templates (published global ones and those of the active institution) that apply to the query.</summary>
        Task<IReadOnlyList<EligibleTemplate>> FindAsync(EligibilityQuery query);

        /// <summary>School years (start years) in which a generation, between from and to, follows the template: for the catalog cards.</summary>
        string DescribeCohorts(short? from, short? to);
    }

    public class CurriculumTemplateEligibilityService : ICurriculumTemplateEligibilityService
    {
        private readonly ApplicationDbContext _db;

        public CurriculumTemplateEligibilityService(ApplicationDbContext db) => _db = db;

        public int CohortOf(EligibilityQuery query, byte entryGradeNumber) =>
            query.CohortYear ?? query.SchoolYearStartYear - (query.GradeNumber - entryGradeNumber);

        public EligibilityResult Evaluate(EligibilityTemplate t, EligibilityQuery q) => EvaluateStatic(t, q);

        public static int Cohort(EligibilityQuery q, byte entry) => q.CohortYear ?? q.SchoolYearStartYear - (q.GradeNumber - entry);

        public static EligibilityResult EvaluateStatic(EligibilityTemplate t, EligibilityQuery q)
        {
            var reasons = new List<string>();
            var cohort = Cohort(q, t.EntryGradeNumber);
            if (!q.IncludeUnpublished && t.Status != CurriculumTemplateStatus.Published) reasons.Add(EligibilityReasons.NotPublished);
            if (!t.Grades.Contains(q.GradeNumber)) reasons.Add(EligibilityReasons.GradeNotIncluded);
            if (t.FromCohort != null && cohort < t.FromCohort || t.ToCohort != null && cohort > t.ToCohort) reasons.Add(EligibilityReasons.CohortOutside);
            if (t.EffectiveFrom != null && q.SchoolYearStartYear < t.EffectiveFrom || t.EffectiveTo != null && q.SchoolYearStartYear > t.EffectiveTo)
                reasons.Add(EligibilityReasons.SchoolYearOutside);
            if (!Same(t.CycleCode, q.CycleCode)) reasons.Add(EligibilityReasons.CycleMismatch);
            if (!Same(t.TrackCode, q.TrackCode)) reasons.Add(EligibilityReasons.TrackMismatch);
            if (!Same(t.ProfileCode, q.ProfileCode)) reasons.Add(EligibilityReasons.ProfileMismatch);
            if (!Same(t.SpecializationCode, q.SpecializationCode)) reasons.Add(EligibilityReasons.SpecializationMismatch);
            if (!Same(t.StudyRegimeCode, q.StudyRegimeCode)) reasons.Add(EligibilityReasons.RegimeMismatch);
            if (!Same(t.EducationFormCode, q.EducationFormCode)) reasons.Add(EligibilityReasons.FormMismatch);
            if (!Same(t.TeachingLanguageCode, q.TeachingLanguageCode)) reasons.Add(EligibilityReasons.LanguageMismatch);
            return new EligibilityResult(reasons.Count == 0, cohort, reasons);
        }

        /// <summary>Empty in the template = any value; set in the template = the same code (case-insensitive) in the query.</summary>
        private static bool Same(string? template, string? query)
        {
            if (string.IsNullOrWhiteSpace(template)) return true;
            return !string.IsNullOrWhiteSpace(query) && string.Equals(template.Trim(), query.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public async Task<IReadOnlyList<EligibleTemplate>> FindAsync(EligibilityQuery query)
        {
            var templates = await _db.CurriculumTemplates.AsNoTracking().Include(t => t.Grades)
                .Where(t => query.IncludeUnpublished || t.Status == CurriculumTemplateStatus.Published)
                .Where(t => t.InstitutionId != null || t.Status == CurriculumTemplateStatus.Published)
                .ToListAsync();
            return templates
                .Select(t => new EligibleTemplate(t.Id, t.InstitutionId, t.Code, t.Name, t.VersionNumber, Evaluate(EligibilityTemplate.Of(t), query)))
                .Where(e => e.Result.IsEligible)
                .OrderBy(e => e.InstitutionId == null).ThenBy(e => e.Code).ThenByDescending(e => e.VersionNumber)
                .ToList();
        }

        public string DescribeCohorts(short? from, short? to) => Cohorts(from, to);

        public static string Cohorts(short? from, short? to) => (from, to) switch
        {
            (null, null) => "*",
            ({ } f, null) => $"{f}–{f + 1} →",
            (null, { } t) => $"→ {t}–{t + 1}",
            ({ } f, { } t) when f == t => $"{f}–{f + 1}",
            ({ } f, { } t) => $"{f}–{f + 1} … {t}–{t + 1}"
        };
    }
}
