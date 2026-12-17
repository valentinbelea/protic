using System.Collections.Generic;
using System.Linq;

namespace DocumentPortal.Models.Curriculum
{
    /// <summary>
    /// Initial standard nomenclature, inserted once by the migration with fixed ids. The codes are those of the quick
    /// setup of the education structure and of the predefined subjects, so institutions configured with them are
    /// recognized automatically. Only nomenclature elements: no hours, no framework plan content.
    /// </summary>
    public static class CurriculumSeed
    {
        public sealed record Std(int Id, StandardKind Kind, string Code, string Name, string? ShortName = null,
            int? ParentId = null, byte? GradeFrom = null, byte? GradeTo = null);

        public sealed record Entry(int Id, string Code, string Name, string? Description);

        public static readonly IReadOnlyList<Std> StandardItems = Build();

        private static List<Std> Build()
        {
            var list = new List<Std>
            {
                new(1, StandardKind.Cycle, "PRI", "Învățământ primar", null, null, 0, 4),
                new(2, StandardKind.Cycle, "GIM", "Învățământ gimnazial", null, null, 5, 8),
                new(3, StandardKind.Cycle, "LIC", "Învățământ liceal", null, null, 9, 12),

                new(11, StandardKind.Track, "TEO", "Teoretică"),
                new(12, StandardKind.Track, "TEH", "Tehnologică"),
                new(13, StandardKind.Track, "VOC", "Vocațională"),

                new(21, StandardKind.Profile, "REAL", "Real", null, 11),
                new(22, StandardKind.Profile, "UMAN", "Umanist", null, 11),
                new(23, StandardKind.Profile, "TEHNIC", "Tehnic", null, 12),
                new(24, StandardKind.Profile, "SERV", "Servicii", null, 12),
                new(25, StandardKind.Profile, "RNPM", "Resurse naturale și protecția mediului", null, 12),
                new(26, StandardKind.Profile, "ART", "Artistic", null, 13),
                new(27, StandardKind.Profile, "SPORT", "Sportiv", null, 13),
                new(28, StandardKind.Profile, "PED", "Pedagogic", null, 13),
                new(29, StandardKind.Profile, "TEOL", "Teologic", null, 13),
                new(30, StandardKind.Profile, "MIL", "Militar", null, 13),

                new(41, StandardKind.Specialization, "MI", "Matematică-informatică", "Mate-info", 21),
                new(42, StandardKind.Specialization, "SN", "Științe ale naturii", "Șt. naturii", 21),
                new(43, StandardKind.Specialization, "FIL", "Filologie", "Filologie", 22),
                new(44, StandardKind.Specialization, "SS", "Științe sociale", "Șt. sociale", 22),

                new(51, StandardKind.StudyRegime, "NORMAL", "Normal"),
                new(52, StandardKind.StudyRegime, "INTENSIV", "Intensiv"),
                new(53, StandardKind.StudyRegime, "BILINGV", "Bilingv"),

                new(201, StandardKind.EducationForm, "ZI", "Cu frecvență – cursuri de zi"),
                new(202, StandardKind.EducationForm, "SERAL", "Cu frecvență – cursuri serale"),
                new(203, StandardKind.EducationForm, "FR", "Cu frecvență redusă"),
            };

            var subjects = new (string Code, string Name, string Short)[]
            {
                ("LLR", "Limba și literatura română", "Rom"), ("MATE", "Matematică", "Mat"), ("INFO", "Informatică", "Info"),
                ("TIC", "Tehnologia informației și a comunicațiilor", "TIC"), ("INFOTIC", "Informatică și TIC", "Info-TIC"),
                ("FIZ", "Fizică", "Fiz"), ("CHIM", "Chimie", "Chim"), ("BIO", "Biologie", "Bio"), ("IST", "Istorie", "Ist"),
                ("GEO", "Geografie", "Geo"), ("ENG", "Limba engleză", "Engl"), ("FRA", "Limba franceză", "Fr"),
                ("GER", "Limba germană", "Germ"), ("SPA", "Limba spaniolă", "Sp"), ("EFS", "Educație fizică și sport", "EFS"),
                ("MUZ", "Educație muzicală", "Muz"), ("PLAST", "Educație plastică", "Plast"), ("TEHN", "Educație tehnologică", "Tehn"),
                ("EDSOC", "Educație socială", "Ed.soc"), ("REL", "Religie", "Rel"), ("LOG", "Logică", "Log"),
                ("PSIH", "Psihologie", "Psih"), ("ECON", "Economie", "Ec"), ("SOC", "Sociologie", "Soc"),
                ("FIL", "Filosofie", "Fil"), ("CONS", "Consiliere și orientare", "Cons"), ("DIR", "Dirigenție", "Dir")
            };
            list.AddRange(subjects.Select((s, i) => new Std(101 + i, StandardKind.Subject, s.Code, s.Name, s.Short)));

            var languages = new (string Code, string Name)[]
            {
                ("RO", "Română"), ("HU", "Maghiară"), ("DE", "Germană"), ("UK", "Ucraineană"), ("SR", "Sârbă"),
                ("SK", "Slovacă"), ("CS", "Cehă"), ("HR", "Croată"), ("BG", "Bulgară"), ("TR", "Turcă"),
                ("EN", "Engleză"), ("FR", "Franceză"), ("ES", "Spaniolă"), ("IT", "Italiană")
            };
            list.AddRange(languages.Select((l, i) => new Std(301 + i, StandardKind.TeachingLanguage, l.Code, l.Name)));
            return list;
        }

        public static readonly IReadOnlyList<Entry> Components = new Entry[]
        {
            new(1, "TC", "Trunchi comun", null),
            new(2, "CD", "Curriculum diferențiat", null),
            new(3, "CDS", "Curriculum la decizia școlii", null),
            new(4, "CDL", "Curriculum în dezvoltare locală", null),
            new(5, "CS", "Curriculum de specialitate", null),
            new(6, "CDEOS", "Curriculum la decizia elevului din oferta școlii", null)
        };

        public static readonly IReadOnlyList<Entry> Areas = new Entry[]
        {
            new(1, "LC", "Limbă și comunicare", null),
            new(2, "MSN", "Matematică și științe ale naturii", null),
            new(3, "OS", "Om și societate", null),
            new(4, "ARTE", "Arte", null),
            new(5, "EFS", "Educație fizică, sport și sănătate", null),
            new(6, "TEH", "Tehnologii", null),
            new(7, "CO", "Consiliere și orientare", null)
        };
    }
}
