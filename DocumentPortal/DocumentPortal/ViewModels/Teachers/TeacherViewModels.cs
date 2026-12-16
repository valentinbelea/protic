using System;
using System.Collections.Generic;
using System.Globalization;
using DocumentPortal.Models.Subjects;
using DocumentPortal.Models.Teachers;
using DocumentPortal.Services.SchoolYears;
using DocumentPortal.Services.Teachers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace DocumentPortal.ViewModels.Teachers
{
    public static class TeacherTabs
    {
        public const string Teachers = "teachers";
        public const string Subjects = "subjects";
        public const string Norms = "norms";

        public static string Normalize(string? tab) => tab is Subjects or Norms ? tab : Teachers;
    }

    public static class TeacherDisplay
    {
        public static readonly EmploymentType[] EmploymentTypes =
            { EmploymentType.Titular, EmploymentType.Substitute, EmploymentType.HourlyPaid, EmploymentType.Cumulative, EmploymentType.Associate };

        public static string Employment(EmploymentType type) => type switch
        {
            EmploymentType.Titular => "Employment: titular",
            EmploymentType.Substitute => "Employment: substitute",
            EmploymentType.HourlyPaid => "Employment: hourly paid",
            EmploymentType.Cumulative => "Employment: cumulative",
            _ => "Employment: associate"
        };

        /// <summary>Hours shown to people ("18", "18,5" in Romanian).</summary>
        public static string Hours(decimal? value) => value == null ? string.Empty : value.Value.ToString("0.#", CultureInfo.CurrentCulture);

        /// <summary>Value of a number input (always with a dot).</summary>
        public static string Number(decimal? value) => value == null ? string.Empty : value.Value.ToString("0.#", CultureInfo.InvariantCulture);
        public static string Number(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
    }

    public class TeacherPageModel
    {
        public string Tab { get; set; } = TeacherTabs.Teachers;
        public TeacherPermissions Permissions { get; set; } = null!;
        public TeacherFilter Filter { get; set; } = new();
        public SchoolYearSelectionModel Selection { get; set; } = new(Array.Empty<SchoolYearOption>(), null);
        public SchoolYearInfo? Year { get; set; }
        public TeacherListResult? Teachers { get; set; }
        public IReadOnlyList<Subject> Subjects { get; set; } = Array.Empty<Subject>();
        public TeacherSubjectMatrix? Matrix { get; set; }
        public TeacherNormGrid? Norms { get; set; }
        /// <summary>The user has no own record and no full view: the norms tab shows nothing.</summary>
        public bool NormsUnavailable { get; set; }
    }

    public class TeacherFormModel
    {
        public int? Id { get; set; }
        public int? YearId { get; set; }
        public string? RowVersion { get; set; }
        /// <summary>Tab of the dialog opened first: general, subjects or norm.</summary>
        public string? Section { get; set; }
        public TeacherInput Input { get; set; } = new();

        [BindNever, ValidateNever] public SchoolYearInfo? Year { get; set; }
        [BindNever, ValidateNever] public IReadOnlyList<Subject> Subjects { get; set; } = Array.Empty<Subject>();
        [BindNever, ValidateNever] public IReadOnlyList<LinkableUser> Users { get; set; } = Array.Empty<LinkableUser>();
        [BindNever, ValidateNever] public bool CanLinkAccounts { get; set; }
        /// <summary>The identity is used by other institutions: its common data is read only here.</summary>
        [BindNever, ValidateNever] public bool IdentityLocked { get; set; }
        [BindNever, ValidateNever] public string? Username { get; set; }
    }

    public class TeacherCopyFormModel
    {
        public int YearId { get; set; }
        public TeacherCopyInput Input { get; set; } = new();
        [BindNever, ValidateNever] public TeacherCopyPreview? Preview { get; set; }
    }
}
