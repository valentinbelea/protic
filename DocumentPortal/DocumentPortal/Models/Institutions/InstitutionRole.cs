using System.Collections.Generic;

namespace DocumentPortal.Models.Institutions
{
    /// <summary>Role a user can hold inside one institution (catalog, seeded).</summary>
    public class InstitutionRole
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        /// <summary>English name, also the localization key.</summary>
        public string Name { get; set; } = string.Empty;
        public int SortOrder { get; set; }
    }

    /// <summary>Codes of the institution roles. Distinct from the global role "Admin" (platform administrator).</summary>
    public static class InstitutionRoleCodes
    {
        public const string InstitutionAdmin = "InstitutionAdmin";
        public const string TimetableManager = "TimetableManager";
        public const string Director = "Director";
        public const string Secretariat = "Secretariat";
        public const string Teacher = "Teacher";
        public const string Viewer = "Viewer";

        public static readonly IReadOnlyList<string> All = new[]
        {
            InstitutionAdmin, TimetableManager, Director, Secretariat, Teacher, Viewer
        };
    }
}
