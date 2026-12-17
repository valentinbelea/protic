using System;
using System.Collections.Generic;
using DocumentPortal.Models.Institutions;

namespace DocumentPortal.Models.Structure
{
    /// <summary>
    /// Common columns of the education-structure nomenclatures: they belong to an institution, are independent
    /// of the school year, are ordered by DisplayOrder and are deactivated rather than deleted once used.
    /// </summary>
    public abstract class StructureEntity : IInstitutionScoped
    {
        public int Id { get; set; }
        public int InstitutionId { get; set; }
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    }

    /// <summary>Nomenclature identified by a code (unique in the institution) and a name.</summary>
    public abstract class CodedEntity : StructureEntity
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>Standard element this one is associated with (confirmed mapping, reused by the takeovers of templates).</summary>
        public int? StandardItemId { get; set; }
    }

    public abstract class DescribedEntity : CodedEntity
    {
        public string? Description { get; set; }
    }

    /// <summary>
    /// Education cycle (primary, lower secondary, upper secondary…) with a configurable interval of grades:
    /// 0 = preparatory class. Intervals of different cycles may overlap (e.g. day and extended high school).
    /// </summary>
    public class EducationCycle : CodedEntity
    {
        public byte GradeFrom { get; set; }
        public byte GradeTo { get; set; }
        public string Color { get; set; } = "#DCE8FB";

        public List<GradeLevel> GradeLevels { get; set; } = new();
    }

    /// <summary>
    /// Year of study of a cycle (V, VI, IX…), not a concrete class (V A, IX C), which comes later.
    /// Generated from the interval of the cycle; names are editable.
    /// </summary>
    public class GradeLevel : StructureEntity
    {
        public int EducationCycleId { get; set; }
        public byte GradeNumber { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public string ShortName { get; set; } = string.Empty;

        public EducationCycle? EducationCycle { get; set; }
    }

    /// <summary>Track (filieră): theoretical, technological, vocational. Optional for cycles that do not use it.</summary>
    public class EducationTrack : DescribedEntity
    {
        public List<EducationTrackCycle> Cycles { get; set; } = new();
    }

    /// <summary>Cycles in which a track is used (many to many, same institution).</summary>
    public class EducationTrackCycle : IInstitutionScoped
    {
        public int InstitutionId { get; set; }
        public int EducationTrackId { get; set; }
        public int EducationCycleId { get; set; }

        public EducationTrack? EducationTrack { get; set; }
        public EducationCycle? EducationCycle { get; set; }
    }

    /// <summary>Profile of a track (Real, Umanist, Tehnic…).</summary>
    public class Profile : DescribedEntity
    {
        public int EducationTrackId { get; set; }
        public EducationTrack? EducationTrack { get; set; }
    }

    /// <summary>Specialization of a profile (MI – Matematică-informatică). The track is deduced from the profile.</summary>
    public class Specialization : DescribedEntity
    {
        public int ProfileId { get; set; }
        public string? ShortName { get; set; }

        public Profile? Profile { get; set; }
    }

    /// <summary>
    /// Study regime (normal, intensive, bilingual), independent of the specialization. The intensive subject and
    /// the teaching language are configured later, on the class and the curriculum plan.
    /// </summary>
    public class StudyRegime : DescribedEntity
    {
    }
}
