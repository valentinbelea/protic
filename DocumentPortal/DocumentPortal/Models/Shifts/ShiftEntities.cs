using System;
using System.Collections.Generic;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Models.Structure;

namespace DocumentPortal.Models.Shifts
{
    /// <summary>
    /// Shift of a school year (Morning, Afternoon, Evening...). Its parameters generate the standard time slots; the end
    /// of the shift is not stored, it follows from the effective slots. Shifts of the same year may overlap.
    /// </summary>
    public class Shift : IInstitutionScoped
    {
        public int Id { get; set; }
        public int InstitutionId { get; set; }
        public int SchoolYearId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        /// <summary>Start of the first lesson of the standard program.</summary>
        public TimeOnly StartTime { get; set; }
        public byte LessonDurationMinutes { get; set; }
        /// <summary>Usual break between two lessons (a special break replaces it).</summary>
        public byte BreakDurationMinutes { get; set; }
        /// <summary>Number of lessons of the standard program (1–14).</summary>
        public byte MaxLessonsPerDay { get; set; }
        public string Color { get; set; } = "#DCE8FB";
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public string? Notes { get; set; }

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public SchoolYear? SchoolYear { get; set; }
        public List<ShiftBreak> Breaks { get; set; } = new();
        public List<TimeSlot> TimeSlots { get; set; } = new();
        public List<ShiftGradeLevel> GradeLevels { get; set; } = new();
    }

    /// <summary>Special break of the standard program (e.g. the long break of 20 minutes after lesson 3); it replaces the usual break.</summary>
    public class ShiftBreak : IInstitutionScoped
    {
        public int Id { get; set; }
        public int InstitutionId { get; set; }
        public int ShiftId { get; set; }
        /// <summary>The break follows this lesson; never the last lesson.</summary>
        public byte AfterLessonNo { get; set; }
        public byte DurationMinutes { get; set; }
        public string? Name { get; set; }

        public Shift? Shift { get; set; }
    }

    /// <summary>
    /// Concrete lesson interval of a shift. DayOfWeek NULL = standard program, valid on every working day; a value
    /// (1 = Monday ... 7 = Sunday) belongs to the complete custom program of that day, which replaces the standard one.
    /// The usual breaks are the gaps between consecutive slots.
    /// </summary>
    public class TimeSlot : IInstitutionScoped
    {
        public int Id { get; set; }
        public int InstitutionId { get; set; }
        public int ShiftId { get; set; }
        public byte? DayOfWeek { get; set; }
        public byte LessonNo { get; set; }
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        /// <summary>Fixed reference point: kept when the slots are regenerated with "keep the manual changes".</summary>
        public bool IsManuallyEdited { get; set; }
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }

        public Shift? Shift { get; set; }
    }

    /// <summary>Default shift of a level of study in a school year (used when classes are created; a class may differ).</summary>
    public class ShiftGradeLevel : IInstitutionScoped
    {
        public int ShiftId { get; set; }
        public int GradeLevelId { get; set; }
        /// <summary>Copy of the shift's year: one default shift per level and year (unique index).</summary>
        public int SchoolYearId { get; set; }
        public int InstitutionId { get; set; }

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }

        public Shift? Shift { get; set; }
        public GradeLevel? GradeLevel { get; set; }
    }
}
