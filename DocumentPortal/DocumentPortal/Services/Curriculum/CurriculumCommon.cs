using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.Curriculum;
using DocumentPortal.Services.Institutions;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Curriculum
{
    /// <summary>Messages (localization keys) of the curriculum services.</summary>
    public static class CurriculumMessages
    {
        public const string NotDraft = "Only a draft can be changed. Create a new version to change a published template.";
        public const string CodeExists = "A template with this code already exists.";
        public const string CodeInvalid = "The code may contain only letters, digits, dot, dash and underscore.";
        public const string NameRequired = "The name is required.";
        public const string UnknownStandard = "Unknown standard code {0} ({1}).";
        public const string InactiveStandard = "The standard element {0} is inactive.";
        public const string CycleRequired = "The education cycle is required.";
        public const string FormRequired = "The form of education is required.";
        public const string RegimeRequired = "The study regime is required.";
        public const string GradeOutsideCycle = "Grade {0} is outside the education cycle ({1}–{2}).";
        public const string EntryOutsideCycle = "The entry grade is outside the education cycle.";
        public const string NoGrades = "Choose at least one grade.";
        public const string NoItems = "The template has no subjects.";
        public const string ItemWithoutHours = "The line {0} has no hours.";
        public const string GradeWithoutHours = "Grade {0} has no hours.";
        public const string SubjectRequired = "Choose a subject or write a label.";
        public const string SubjectNotStandard = "A global template uses only standard subjects.";
        public const string ActivityNotSystem = "A global template uses only system activity types.";
        public const string ActivityInvalid = "The activity type is not available.";
        public const string HoursInvalid = "Invalid hours for grade {0}: use values between 0 and 60 (e.g. 0.5), the minimum not above the maximum.";
        public const string SpecWithoutProfile = "The specialization belongs to the profile {0}.";
        public const string ProfileWithoutTrack = "The profile belongs to the track {0}.";
        public const string CohortsInvalid = "The generations interval is invalid.";
        public const string EffectiveInvalid = "The validity interval is invalid.";
        public const string YearInvalid = "Use a year between 1990 and 2100.";
        public const string NewerVersionExists = "A newer version of this template already exists.";
        public const string DraftExists = "The family already has a draft version ({0}).";
        public const string EligibleOverlap = "The published template {0} v{1} applies to the same combination, generations and grades: check that both are meant to coexist (e.g. a pilot or a special section), otherwise close or archive one of them or narrow the generations.";
        public const string HasDependents = "The template is used by other templates (copies or versions) and cannot be deleted.";
        public const string NotPublished = "Only a published template can be used.";
        public const string NotGlobal = "Only a global template can be official.";
        public const string OfficialNeedsSource = "Fill in the source document (name and number or date) before marking the template as official.";
        public const string CloseOnlyNarrows = "The end of applicability can only be set or brought earlier, not after the current end or before the start.";
        public const string AlreadyTakenOver = "This version was already taken over by the institution as {0}.";
        public const string UnresolvedMappings = "Resolve the required associations before confirming ({0}).";
        public const string LocalAlreadyMapped = "{0} is already associated with the standard element {1}.";
        public const string LocalInvalid = "The chosen element is not available.";
        public const string CannotCreate = "{0} cannot be created: the code or the name is already used, or you are not allowed to create it.";
        public const string MappingDuplicate = "Two elements cannot be associated with the same standard element ({0}).";
        public const string UrlInvalid = "The address must start with http:// or https://.";
        public const string ArchivedReadOnly = "An archived template cannot be changed.";
    }

    /// <summary>Write transactions of the curriculum templates: the institution row, or an application lock for the global catalog.</summary>
    internal static class CurriculumTx
    {
        public static Task<T> RunAsync<T>(ApplicationDbContext db, int? institutionId, Func<Task<T>> work, Func<T> conflict)
            where T : ServiceResult =>
            institutionId != null ? InstitutionTx.RunAsync(db, institutionId.Value, work, conflict) : RunGlobalAsync(db, work, conflict);

        private static async Task<T> RunGlobalAsync<T>(ApplicationDbContext db, Func<Task<T>> work, Func<T> conflict) where T : ServiceResult
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            try
            {
                await db.Database.ExecuteSqlRawAsync(
                    "DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'ProTIC.CurriculumCatalog', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000; IF @r < 0 THROW 51000, N'Lock timeout', 1;");
                var result = await work();
                if (result.Succeeded) await tx.CommitAsync();
                else
                {
                    await tx.RollbackAsync();
                    db.ChangeTracker.Clear();
                }
                return result;
            }
            catch (Exception ex) when (DbErrors.IsUniqueViolation(ex) || DbErrors.IsConcurrencyConflict(ex))
            {
                try { await tx.RollbackAsync(); } catch (InvalidOperationException) { }
                db.ChangeTracker.Clear();
                return conflict();
            }
        }
    }

    /// <summary>The standard nomenclature, loaded once: lookups by kind and code.</summary>
    public sealed class StandardLookup
    {
        private readonly Dictionary<(StandardKind, string), StandardNomenclatureItem> _byCode;
        public IReadOnlyDictionary<int, StandardNomenclatureItem> ById { get; }
        public IReadOnlyList<StandardNomenclatureItem> All { get; }

        public StandardLookup(IReadOnlyList<StandardNomenclatureItem> items)
        {
            All = items;
            ById = items.ToDictionary(i => i.Id);
            _byCode = items.ToDictionary(i => (i.Kind, i.Code.ToUpperInvariant()));
        }

        public static async Task<StandardLookup> LoadAsync(ApplicationDbContext db) =>
            new(await db.StandardNomenclatureItems.AsNoTracking().OrderBy(i => i.Kind).ThenBy(i => i.DisplayOrder).ThenBy(i => i.Name).ToListAsync());

        public StandardNomenclatureItem? Find(StandardKind kind, string? code) =>
            string.IsNullOrWhiteSpace(code) ? null : _byCode.GetValueOrDefault((kind, code.Trim().ToUpperInvariant()));

        public string? Name(StandardKind kind, string? code) => Find(kind, code)?.Name;

        public IEnumerable<StandardNomenclatureItem> OfKind(StandardKind kind) => All.Where(i => i.Kind == kind);
    }

    internal static class CurriculumText
    {
        public static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        public static string? Code(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToUpperInvariant();

        public static bool ValidCode(string code) => code.Length > 0 && code.All(c => char.IsLetterOrDigit(c) && c < 128 || c is '.' or '-' or '_');

        /// <summary>Name without diacritics, case and extra spaces: used only to detect equal names (never similar ones).</summary>
        public static string NormalizeName(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            var d = value.Trim().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(d.Length);
            var space = false;
            foreach (var c in d)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                if (char.IsWhiteSpace(c)) { if (!space) sb.Append(' '); space = true; continue; }
                space = false;
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        public static string Hours(decimal? value) => value == null ? string.Empty
            : value.Value.ToString(value.Value == decimal.Truncate(value.Value) ? "0" : "0.##", CultureInfo.CurrentCulture);

        public static bool TryHours(string? text, out decimal? value)
        {
            value = null;
            if (string.IsNullOrWhiteSpace(text)) return true;
            var t = text.Trim().Replace(',', '.');
            if (!decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out var d)) return false;
            value = decimal.Round(d, 2);
            return value >= 0 && value <= Data.Configurations.Curriculum.CurriculumLimits.MaxWeeklyHours;
        }
    }
}
