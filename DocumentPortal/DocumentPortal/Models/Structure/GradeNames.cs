namespace DocumentPortal.Models.Structure
{
    /// <summary>Default Romanian names of the grades: 0 → Clasa pregătitoare (P), 1 → Clasa I, 5 → Clasa a V-a (V).</summary>
    public static class GradeNames
    {
        public const byte MinGrade = 0;
        public const byte MaxGrade = 14;

        private static readonly string[] Roman =
            { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII", "XIII", "XIV" };

        public static string ShortName(int grade) => grade == 0 ? "P" : Roman[grade];

        public static string DisplayName(int grade) => grade switch
        {
            0 => "Clasa pregătitoare",
            1 => "Clasa I",
            _ => $"Clasa a {Roman[grade]}-a"
        };
    }
}
