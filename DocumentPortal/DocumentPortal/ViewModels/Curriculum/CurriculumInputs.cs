using System;
using System.Collections.Generic;
using DocumentPortal.Models.Curriculum;

namespace DocumentPortal.ViewModels.Curriculum
{
    /// <summary>
    /// Header of a template. Global templates use standard codes (cycle, track, profile, specialization, regime);
    /// institutional ones use the own nomenclature of the institution (ids), the standard codes following from the
    /// confirmed associations. Form and teaching language are standard codes in both.
    /// </summary>
    public class TemplateInput
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }

        public string? CycleCode { get; set; }
        public string? TrackCode { get; set; }
        public string? ProfileCode { get; set; }
        public string? SpecializationCode { get; set; }
        public string? StudyRegimeCode { get; set; }

        public int? CycleId { get; set; }
        public int? TrackId { get; set; }
        public int? ProfileId { get; set; }
        public int? SpecializationId { get; set; }
        public int? StudyRegimeId { get; set; }

        public string EducationFormCode { get; set; } = "ZI";
        public string? TeachingLanguageCode { get; set; }
        public byte? EntryGradeNumber { get; set; }
        public List<byte> Grades { get; set; } = new();

        public short? ApplicableFromCohortYear { get; set; }
        public short? ApplicableToCohortYear { get; set; }
        public short? EffectiveFromSchoolYear { get; set; }
        public short? EffectiveToSchoolYear { get; set; }

        public string? SourceDocumentName { get; set; }
        public string? SourceDocumentNumber { get; set; }
        public DateTime? SourceDocumentDate { get; set; }
        public string? SourceAnnex { get; set; }
        public string? SourceUrl { get; set; }
        public string? Notes { get; set; }
        public string? RowVersion { get; set; }
    }

    public class ItemHoursInput
    {
        public byte GradeNumber { get; set; }
        public string? Weekly { get; set; }
        public string? Min { get; set; }
        public string? Max { get; set; }
        public short? Annual { get; set; }
    }

    /// <summary>A line of a template: StandardSubjectId (global templates) or SubjectId (institutional), or only a label.</summary>
    public class ItemInput
    {
        public int? AreaId { get; set; }
        public int? ComponentId { get; set; }
        public int? StandardSubjectId { get; set; }
        public int? SubjectId { get; set; }
        public string? Label { get; set; }
        public int? ActivityTypeId { get; set; }
        public CurriculumRequirement Requirement { get; set; } = CurriculumRequirement.Mandatory;
        public int? DisplayOrder { get; set; }
        public string? Notes { get; set; }
        public List<ItemHoursInput> Hours { get; set; } = new();
        public string? RowVersion { get; set; }
    }

    public class DuplicateInput
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }

    public class CloseApplicabilityInput
    {
        public short? ApplicableToCohortYear { get; set; }
        public short? EffectiveToSchoolYear { get; set; }
    }

    /// <summary>Filters of the catalog and of the institution's templates.</summary>
    public class TemplateFilter
    {
        public string? Q { get; set; }
        public string? Cycle { get; set; }
        public byte? Grade { get; set; }
        public string? Track { get; set; }
        public string? Profile { get; set; }
        public string? Specialization { get; set; }
        public string? Regime { get; set; }
        /// <summary>Generation (start year of the entry school year).</summary>
        public short? Cohort { get; set; }
        /// <summary>School year (start year) in which the template is valid.</summary>
        public short? SchoolYear { get; set; }
        /// <summary>all / official / unofficial.</summary>
        public string? Official { get; set; }
        /// <summary>Applies, for at least one of its grades, in the school year selected in the timetable area.</summary>
        public bool Compatible { get; set; }
        /// <summary>all / draft / published / archived (own templates and the administration).</summary>
        public string? Status { get; set; }
        /// <summary>Ministerial order of the source document ("number/year").</summary>
        public string? Order { get; set; }
        /// <summary>Situation in the reference school year (<see cref="Services.Curriculum.TemplateLifecycle"/>).</summary>
        public string? Lifecycle { get; set; }
        /// <summary>cards / table.</summary>
        public string? View { get; set; }
        public string? Sort { get; set; }

        public bool IsTable => string.Equals(View, "table", StringComparison.OrdinalIgnoreCase);
    }

    public class TakeoverRowInput
    {
        public StandardKind Kind { get; set; }
        public int StandardId { get; set; }
        public int? LocalId { get; set; }
        public bool Create { get; set; }
    }

    /// <summary>The dialog "Take over in the institution": steps template, grades, mappings, preview.</summary>
    public class TakeoverInput
    {
        public int TemplateId { get; set; }
        public int Step { get; set; } = 1;
        /// <summary>next / back / save.</summary>
        public string? Action { get; set; }
        public List<byte> Grades { get; set; } = new();
        public bool GradesChosen { get; set; }
        public List<TakeoverRowInput> Rows { get; set; } = new();
        public string? Code { get; set; }
        public string? Name { get; set; }
    }

    public class MappingRowInput
    {
        public int LocalId { get; set; }
        public int? StandardId { get; set; }
    }

    public class MappingsInput
    {
        public StandardKind Kind { get; set; } = StandardKind.Subject;
        public List<MappingRowInput> Rows { get; set; } = new();
    }

    public class StandardItemInput
    {
        public StandardKind Kind { get; set; } = StandardKind.Subject;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? ShortName { get; set; }
        public string? Description { get; set; }
        public int? ParentId { get; set; }
        public byte? GradeFrom { get; set; }
        public byte? GradeTo { get; set; }
        public int? DisplayOrder { get; set; }
        public string? RowVersion { get; set; }
    }

    public class CatalogEntryInput
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int? DisplayOrder { get; set; }
        public string? RowVersion { get; set; }
    }
}
