using System;
using System.Collections.Generic;
using DocumentPortal.Models.Institutions;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Models.Subjects;

namespace DocumentPortal.Models.Teachers
{
    /// <summary>Employment type of a teacher in an institution, for one school year.</summary>
    public enum EmploymentType : byte
    {
        Titular = 1,
        Substitute = 2,
        HourlyPaid = 3,
        Cumulative = 4,
        Associate = 5
    }

    /// <summary>
    /// Identity of a person who teaches. Not institution scoped: the same person may teach in several institutions
    /// (one <see cref="TeacherInstitution"/> per institution). Not to be confused with the institutional role Teacher.
    /// The query filter shows only the teachers with a membership in the active institution.
    /// </summary>
    public class Teacher
    {
        public int Id { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        /// <summary>Title such as "prof.", "prof. dr.", "ing.".</summary>
        public string? Title { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        /// <summary>Associated user account; a user account has at most one teacher identity.</summary>
        public int? UserId { get; set; }

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public User? User { get; set; }
        public List<TeacherInstitution> Institutions { get; set; } = new();

        public string FullName => $"{LastName} {FirstName}".Trim();
    }

    /// <summary>The teacher in one institution: code, compact name, color and the institution-specific data.</summary>
    public class TeacherInstitution : IInstitutionScoped
    {
        public int Id { get; set; }
        public int TeacherId { get; set; }
        public int InstitutionId { get; set; }
        /// <summary>Short code, unique in the institution (shown in the timetable cells).</summary>
        public string ShortCode { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string Color { get; set; } = "#DCE8FB";
        public bool IsActive { get; set; } = true;
        /// <summary>Internal notes of the institution.</summary>
        public string? Notes { get; set; }

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public Teacher? Teacher { get; set; }
        public List<TeacherSubject> Subjects { get; set; } = new();
        public List<TeacherYearSetting> YearSettings { get; set; } = new();
    }

    /// <summary>
    /// Subject the teacher can teach in the institution (not an actual assignment to classes). At most one active
    /// primary subject per teacher in an institution.
    /// </summary>
    public class TeacherSubject : IInstitutionScoped
    {
        public int TeacherInstitutionId { get; set; }
        public int SubjectId { get; set; }
        public int InstitutionId { get; set; }
        public bool IsPrimary { get; set; }
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }

        public TeacherInstitution? TeacherInstitution { get; set; }
        public Subject? Subject { get; set; }
    }

    /// <summary>
    /// Norm and limits of a teacher in an institution for one school year. The norm counts only the hours of this
    /// institution. Null values mean "not specified".
    /// </summary>
    public class TeacherYearSetting : IInstitutionScoped
    {
        public int Id { get; set; }
        public int InstitutionId { get; set; }
        public int TeacherInstitutionId { get; set; }
        public int SchoolYearId { get; set; }
        public EmploymentType? EmploymentType { get; set; }
        public decimal? TeachingNormHours { get; set; }
        public decimal? MaxWeeklyHours { get; set; }
        public byte? MinDailyHours { get; set; }
        public byte? MaxDailyHours { get; set; }
        public byte? MaxGapsPerDay { get; set; }
        public byte? MaxGapsPerWeek { get; set; }
        /// <summary>Number of free days wished per week (fewer than the working days of the year).</summary>
        public byte? DesiredFreeDays { get; set; }
        public bool IsActive { get; set; } = true;
        public string? Notes { get; set; }

        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public TeacherInstitution? TeacherInstitution { get; set; }
        public SchoolYear? SchoolYear { get; set; }
    }
}
