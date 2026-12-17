using System;
using System.Collections.Generic;
using DocumentPortal.Models.Institutions;

namespace DocumentPortal.Models.Curriculum
{
    /// <summary>
    /// Kinds of the standard (platform-wide) nomenclature. Grade levels, activity types and room types need no kind:
    /// a level is identified by its cycle and its grade number (0–14, the same everywhere), activity and room types by
    /// the codes of the system types (InstitutionId NULL), which every institution shares.
    /// </summary>
    public enum StandardKind : byte
    {
        Cycle = 1,
        Track = 2,
        Profile = 3,
        Specialization = 4,
        StudyRegime = 5,
        Subject = 6,
        EducationForm = 7,
        TeachingLanguage = 8
    }

    /// <summary>
    /// Standard identifier of a nomenclature element, independent of the ids of the institutions (e.g. the standard
    /// subject "INFO – Informatică"). Institutions associate their own elements to it through the StandardItemId column
    /// of their nomenclatures (EducationCycles, EducationTracks, Profiles, Specializations, StudyRegimes, Subjects).
    /// The code never changes once created: templates refer to it.
    /// </summary>
    public class StandardNomenclatureItem
    {
        public int Id { get; set; }
        public StandardKind Kind { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? ShortName { get; set; }
        public string? Description { get; set; }
        /// <summary>Profile → track, specialization → profile.</summary>
        public int? ParentId { get; set; }
        /// <summary>Cycles only: interval of grades (0 = preparatory class).</summary>
        public byte? GradeFrom { get; set; }
        public byte? GradeTo { get; set; }
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public StandardNomenclatureItem? Parent { get; set; }
    }

    /// <summary>Common shape of the curriculum nomenclatures managed by the platform administrator.</summary>
    public abstract class CurriculumCatalogEntry
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    }

    /// <summary>Curricular component: TC, CD, CDȘ, CDL, CS, CDEOȘ… (old and new frameworks side by side).</summary>
    public class CurriculumComponent : CurriculumCatalogEntry
    {
    }

    /// <summary>Curricular area grouping the subjects (Limbă și comunicare, Matematică și științe ale naturii…).</summary>
    public class CurriculumArea : CurriculumCatalogEntry
    {
    }

    public enum CurriculumTemplateStatus : byte
    {
        Draft = 1,
        Published = 2,
        Archived = 3
    }

    public enum CurriculumRequirement : byte
    {
        Mandatory = 1,
        Optional = 2
    }

    /// <summary>How the hours of a cell are given: weekly (fractional allowed), a weekly interval or an annual volume.</summary>
    public enum CurriculumValueKind : byte
    {
        Fixed = 1,
        Range = 2,
        Annual = 3
    }

    /// <summary>Generic curricular positions, particularized later by the institution or the annual plan.</summary>
    public static class CurriculumPositions
    {
        public const string ModernLanguage1 = "LM1";
        public const string ModernLanguage2 = "LM2";
        public const string Optional = "OPT";
        public const string IntegratedOptional = "OPTI";
        public const string Custom = "POS";
        /// <summary>
        /// Budget of hours that the institution distributes (e.g. "CS flexibil", the CDEOȘ interval): counted in the totals
        /// like any line, but it is not a subject.
        /// </summary>
        public const string Budget = "BUG";
        public static readonly string[] All = { ModernLanguage1, ModernLanguage2, Optional, IntegratedOptional, Custom, Budget };
    }

    /// <summary>
    /// Curriculum template (framework plan): global (InstitutionId NULL, platform catalog) or of an institution. Not tied
    /// to a school year. A family is identified by (InstitutionId, Code); each version is a row (VersionNumber,
    /// PreviousVersionId). Content of a published version never changes: a change is a new Draft version.
    /// Codes (EducationCycleCode…) are standard codes; an institutional template also refers to its own nomenclature.
    /// </summary>
    public class CurriculumTemplate : ISharedNomenclature
    {
        public int Id { get; set; }
        public int? InstitutionId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int VersionNumber { get; set; } = 1;
        /// <summary>Template this one was taken over or duplicated from (provenance).</summary>
        public int? SourceTemplateId { get; set; }
        public int? PreviousVersionId { get; set; }
        public CurriculumTemplateStatus Status { get; set; } = CurriculumTemplateStatus.Draft;

        public string? EducationCycleCode { get; set; }
        public string? EducationTrackCode { get; set; }
        public string? ProfileCode { get; set; }
        public string? SpecializationCode { get; set; }
        public string? StudyRegimeCode { get; set; }
        public string EducationFormCode { get; set; } = "ZI";
        public string? TeachingLanguageCode { get; set; }

        /// <summary>Grade by which a generation enters the cycle (e.g. 9 for high school).</summary>
        public byte EntryGradeNumber { get; set; }
        /// <summary>Generations (school year start of the entry grade) the template applies to; NULL = open.</summary>
        public short? ApplicableFromCohortYear { get; set; }
        public short? ApplicableToCohortYear { get; set; }
        /// <summary>Calendar validity (start year of the school year, 2026 = 2026–2027); NULL = open.</summary>
        public short? EffectiveFromSchoolYear { get; set; }
        public short? EffectiveToSchoolYear { get; set; }

        public bool IsOfficial { get; set; }
        /// <summary>Institutional copy changed after it was taken over or duplicated (no longer identical to its source).</summary>
        public bool IsModifiedFromSource { get; set; }
        public string? SourceDocumentName { get; set; }
        public string? SourceDocumentNumber { get; set; }
        public DateTime? SourceDocumentDate { get; set; }
        public string? SourceAnnex { get; set; }
        public string? SourceUrl { get; set; }
        public string? Notes { get; set; }

        /// <summary>
        /// SHA-256 (hex) of the normalized content of the predefined plan file the version was imported from; NULL for a
        /// template not imported from a file. Detects the files already imported and the drafts changed after the import.
        /// </summary>
        public string? SourceContentHash { get; set; }
        /// <summary>The platform administrator confirmed the content against the source document (reset when the content changes).</summary>
        public DateTime? ContentVerifiedAt { get; set; }
        public int? ContentVerifiedByUserId { get; set; }
        /// <summary>
        /// Open problems of the source of an imported version (e.g. an amendment of the order not transcribed yet), one per
        /// line; NULL when the predefined plan file declares its data verified. While set, the content cannot be confirmed.
        /// </summary>
        public string? SourceIssues { get; set; }

        // Own nomenclature of the institution (institutional templates only).
        public int? EducationCycleId { get; set; }
        public int? EducationTrackId { get; set; }
        public int? ProfileId { get; set; }
        public int? SpecializationId { get; set; }
        public int? StudyRegimeId { get; set; }

        public DateTime? PublishedAt { get; set; }
        public int? PublishedByUserId { get; set; }
        public DateTime? ArchivedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public CurriculumTemplate? SourceTemplate { get; set; }
        public CurriculumTemplate? PreviousVersion { get; set; }
        public Structure.EducationCycle? EducationCycle { get; set; }
        public Structure.EducationTrack? EducationTrack { get; set; }
        public Structure.Profile? Profile { get; set; }
        public Structure.Specialization? Specialization { get; set; }
        public Structure.StudyRegime? StudyRegime { get; set; }
        public List<CurriculumTemplateGrade> Grades { get; set; } = new();
        public List<CurriculumTemplateItem> Items { get; set; } = new();
        public List<CurriculumTemplateArea> Areas { get; set; } = new();
        public List<CurriculumTemplateComponent> Components { get; set; } = new();
        public List<CurriculumTemplateReferenceTotal> ReferenceTotals { get; set; } = new();
    }

    /// <summary>A curricular area included in the plan, with its order in the template (the global nomenclature is not changed).</summary>
    public class CurriculumTemplateArea : ISharedNomenclature
    {
        public int Id { get; set; }
        public int CurriculumTemplateId { get; set; }
        public int? InstitutionId { get; set; }
        public int CurriculumAreaId { get; set; }
        public int DisplayOrder { get; set; }

        public CurriculumTemplate? Template { get; set; }
        public CurriculumArea? Area { get; set; }
    }

    /// <summary>A curricular component shown as a column of the template, in order.</summary>
    public class CurriculumTemplateComponent : ISharedNomenclature
    {
        public int Id { get; set; }
        public int CurriculumTemplateId { get; set; }
        public int? InstitutionId { get; set; }
        public int CurriculumComponentId { get; set; }
        public int DisplayOrder { get; set; }

        public CurriculumTemplate? Template { get; set; }
        public CurriculumComponent? Component { get; set; }
    }

    /// <summary>
    /// Reference total of the source document for a grade: the whole grade (no component, no area), a component (e.g. the
    /// budget of optional hours) or an area. Compared with the hours entered; never counted as a subject.
    /// </summary>
    public class CurriculumTemplateReferenceTotal : ISharedNomenclature
    {
        public int Id { get; set; }
        public int CurriculumTemplateId { get; set; }
        public int? InstitutionId { get; set; }
        public int CurriculumTemplateGradeId { get; set; }
        public int? CurriculumComponentId { get; set; }
        public int? CurriculumAreaId { get; set; }
        public decimal? WeeklyHours { get; set; }
        public decimal? MinWeeklyHours { get; set; }
        public decimal? MaxWeeklyHours { get; set; }
        public string? Notes { get; set; }

        public CurriculumTemplateGrade? Grade { get; set; }
        public CurriculumComponent? Component { get; set; }
        public CurriculumArea? Area { get; set; }
    }

    /// <summary>A grade (year of study) included in a template.</summary>
    public class CurriculumTemplateGrade : ISharedNomenclature
    {
        public int Id { get; set; }
        public int CurriculumTemplateId { get; set; }
        /// <summary>Same as the template (denormalized for the institution filter).</summary>
        public int? InstitutionId { get; set; }
        public byte GradeNumber { get; set; }
        public int DisplayOrder { get; set; }
        public string? Notes { get; set; }

        public CurriculumTemplate? Template { get; set; }
    }

    /// <summary>
    /// A line of a template: a subject (standard and/or own) or a labeled line without subject (e.g. "Limba modernă 1",
    /// a pool of CDEOȘ hours), with its component and area. The activity type is set only when the source document
    /// states it; the official hours are never split automatically into theory and laboratory.
    /// </summary>
    public class CurriculumTemplateItem : ISharedNomenclature
    {
        public int Id { get; set; }
        public int CurriculumTemplateId { get; set; }
        public int? InstitutionId { get; set; }
        public int? CurriculumAreaId { get; set; }
        public int? CurriculumComponentId { get; set; }
        public int? StandardSubjectId { get; set; }
        /// <summary>Own subject of the institution (never set in a global template).</summary>
        public int? SubjectId { get; set; }
        public string? Label { get; set; }
        /// <summary>Generic position (LM1, LM2, OPT, OPTI, POS) when the line is not a given subject.</summary>
        public string? PositionCode { get; set; }
        /// <summary>
        /// Row of the matrix: the lines of one subject (or position) share it, one line per curricular component.
        /// Unique per (template, row, component).
        /// </summary>
        public int RowNumber { get; set; }
        public int? ActivityTypeId { get; set; }
        public CurriculumRequirement Requirement { get; set; } = CurriculumRequirement.Mandatory;
        public int DisplayOrder { get; set; }
        public string? Notes { get; set; }
        /// <summary>
        /// Rows with the same code are normally taught by the same teacher in a class (e.g. "INV": the primary school teacher
        /// teaches the integrated subjects). Only information for the later assignment of teachers; NULL = no grouping.
        /// </summary>
        public string? TeacherGroupCode { get; set; }

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public CurriculumTemplate? Template { get; set; }
        public CurriculumArea? Area { get; set; }
        public CurriculumComponent? Component { get; set; }
        public StandardNomenclatureItem? StandardSubject { get; set; }
        public Subjects.Subject? Subject { get; set; }
        public Subjects.ActivityType? ActivityType { get; set; }
        public List<CurriculumTemplateItemHours> Hours { get; set; } = new();
    }

    /// <summary>
    /// Hours of a line on one grade of the template: weekly (fractional, e.g. 0.5), an interval when the document gives
    /// one, annual hours where applicable. Later stages add the organization (theory / laboratory, groups, A/B weeks,
    /// blocks) in separate tables, without changing these official values.
    /// </summary>
    public class CurriculumTemplateItemHours : ISharedNomenclature
    {
        public int Id { get; set; }
        public int CurriculumTemplateId { get; set; }
        public int? InstitutionId { get; set; }
        public int CurriculumTemplateItemId { get; set; }
        public int CurriculumTemplateGradeId { get; set; }
        public decimal? WeeklyHours { get; set; }
        public decimal? MinWeeklyHours { get; set; }
        public decimal? MaxWeeklyHours { get; set; }
        public short? AnnualHours { get; set; }
        public CurriculumValueKind ValueKind { get; set; } = CurriculumValueKind.Fixed;
        /// <summary>The subject does not apply on this grade and component (different from an empty cell or an explicit 0).</summary>
        public bool IsNotApplicable { get; set; }
        /// <summary>Requirement of this cell when it differs from the line (NULL = as the line).</summary>
        public CurriculumRequirement? Requirement { get; set; }
        public string? Notes { get; set; }
        public string? MethodNotes { get; set; }

        public CurriculumTemplateItem? Item { get; set; }
        public CurriculumTemplateGrade? Grade { get; set; }
        public List<CurriculumTemplateActivityHours> Activities { get; set; } = new();
    }

    /// <summary>
    /// Distribution of the weekly hours of a cell on activity types (institutional templates only, e.g. Informatics 3 =
    /// theory 1 + laboratory 2). The cell keeps the curricular value; the distribution is checked against it, never added to it.
    /// </summary>
    public class CurriculumTemplateActivityHours : ISharedNomenclature
    {
        public int Id { get; set; }
        public int CurriculumTemplateId { get; set; }
        public int? InstitutionId { get; set; }
        public int CurriculumTemplateItemHoursId { get; set; }
        public int ActivityTypeId { get; set; }
        public decimal WeeklyHours { get; set; }

        public CurriculumTemplateItemHours? Hours { get; set; }
        public Subjects.ActivityType? ActivityType { get; set; }
    }
}
