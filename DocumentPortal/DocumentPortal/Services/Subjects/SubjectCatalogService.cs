using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.Subjects;
using DocumentPortal.Services.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Subjects
{
    /// <summary>A room rule of a predefined subject; Activity null = general rule. Room types by system code.</summary>
    public sealed record CatalogRule(string? Activity, string RoomType, RoomRequirementLevel Level, bool RequiresEquippedSeat = false);

    public sealed record CatalogSubject(
        string Code, string Name, string Abbreviation, DifficultyLevel Difficulty, string Color,
        IReadOnlyList<string> Activities, IReadOnlyList<CatalogRule> Rules);

    public sealed record CatalogPreviewItem(CatalogSubject Subject, bool Exists, IReadOnlyList<string> ActivityNames,
        IReadOnlyList<(string RoomType, string Color, RoomRequirementLevel Level, bool RequiresEquippedSeat, string? Activity)> Rules);

    public sealed record CatalogApplyResult(int Created, int Skipped);

    public interface ISubjectCatalogService
    {
        /// <summary>The predefined subjects; Exists marks those whose code or name is already used in the institution.</summary>
        Task<ServiceResult<IReadOnlyList<CatalogPreviewItem>>> PreviewAsync();

        /// <summary>
        /// Adds the chosen predefined subjects, with their activities and room rules, in one transaction. Subjects whose
        /// code or name already exists are skipped (existing subjects are never changed).
        /// </summary>
        Task<ServiceResult<CatalogApplyResult>> ApplyAsync(IReadOnlyCollection<string> codes);
    }

    public class SubjectCatalogService : ISubjectCatalogService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public SubjectCatalogService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        private static readonly string[] Theory = { "THEORY" };
        private static readonly string[] TheoryLab = { "THEORY", "LAB" };

        private static CatalogRule[] Classroom => new[] { new CatalogRule(null, "GENERAL", RoomRequirementLevel.Preferred) };

        private static CatalogRule[] WithLab(string lab, bool equipped) => new[]
        {
            new CatalogRule(null, "GENERAL", RoomRequirementLevel.Preferred),
            new CatalogRule(null, lab, RoomRequirementLevel.Allowed),
            new CatalogRule("LAB", lab, RoomRequirementLevel.Mandatory, equipped)
        };

        private static int _color;

        private static CatalogSubject S(string code, string name, string abbreviation, DifficultyLevel difficulty,
            string[]? activities = null, CatalogRule[]? rules = null) =>
            new(code, name, abbreviation, difficulty, SubjectService.Palette[_color++ % SubjectService.Palette.Count],
                activities ?? Theory, rules ?? Classroom);

        /// <summary>Usual subjects of Romanian schools (no link to grades or profiles).</summary>
        public static readonly IReadOnlyList<CatalogSubject> Catalog = new[]
        {
            S("LLR", "Limba și literatura română", "Rom", DifficultyLevel.High),
            S("MATE", "Matematică", "Mat", DifficultyLevel.High),
            S("INFO", "Informatică", "Info", DifficultyLevel.High, TheoryLab, WithLab("INFO", true)),
            S("TIC", "Tehnologia informației și a comunicațiilor", "TIC", DifficultyLevel.Medium, TheoryLab, WithLab("INFO", true)),
            S("INFOTIC", "Informatică și TIC", "Info-TIC", DifficultyLevel.Medium, TheoryLab, WithLab("INFO", true)),
            S("FIZ", "Fizică", "Fiz", DifficultyLevel.High, TheoryLab, WithLab("FIZ", false)),
            S("CHIM", "Chimie", "Chim", DifficultyLevel.High, TheoryLab, WithLab("CHIM", false)),
            S("BIO", "Biologie", "Bio", DifficultyLevel.Medium, TheoryLab, WithLab("BIO", false)),
            S("IST", "Istorie", "Ist", DifficultyLevel.Medium),
            S("GEO", "Geografie", "Geo", DifficultyLevel.Medium),
            S("ENG", "Limba engleză", "Engl", DifficultyLevel.Medium),
            S("FRA", "Limba franceză", "Fr", DifficultyLevel.Medium),
            S("GER", "Limba germană", "Germ", DifficultyLevel.Medium),
            S("SPA", "Limba spaniolă", "Sp", DifficultyLevel.Medium),
            S("EFS", "Educație fizică și sport", "EFS", DifficultyLevel.Low, new[] { "PRACTICE" }, new[]
            {
                new CatalogRule(null, "SPORT", RoomRequirementLevel.Mandatory),
                new CatalogRule(null, "TEREN", RoomRequirementLevel.Mandatory)
            }),
            S("MUZ", "Educație muzicală", "Muz", DifficultyLevel.Low, null, new[]
            {
                new CatalogRule(null, "GENERAL", RoomRequirementLevel.Preferred),
                new CatalogRule(null, "MULTI", RoomRequirementLevel.Allowed)
            }),
            S("PLAST", "Educație plastică", "Plast", DifficultyLevel.Low, null, new[]
            {
                new CatalogRule(null, "GENERAL", RoomRequirementLevel.Preferred),
                new CatalogRule(null, "MULTI", RoomRequirementLevel.Allowed)
            }),
            S("TEHN", "Educație tehnologică", "Tehn", DifficultyLevel.Low, new[] { "THEORY", "WORKSHOP" }, new[]
            {
                new CatalogRule(null, "GENERAL", RoomRequirementLevel.Preferred),
                new CatalogRule("WORKSHOP", "ATELIER", RoomRequirementLevel.Mandatory)
            }),
            S("EDSOC", "Educație socială", "Ed.soc", DifficultyLevel.Low),
            S("REL", "Religie", "Rel", DifficultyLevel.Low),
            S("LOG", "Logică", "Log", DifficultyLevel.Medium),
            S("PSIH", "Psihologie", "Psih", DifficultyLevel.Medium),
            S("ECON", "Economie", "Ec", DifficultyLevel.Medium),
            S("SOC", "Sociologie", "Soc", DifficultyLevel.Medium),
            S("FIL", "Filosofie", "Fil", DifficultyLevel.Medium),
            S("CONS", "Consiliere și orientare", "Cons", DifficultyLevel.Low),
            S("DIR", "Dirigenție", "Dir", DifficultyLevel.Low)
        };

        public async Task<ServiceResult<IReadOnlyList<CatalogPreviewItem>>> PreviewAsync()
        {
            if (!SubjectPermissions.For(_tenant).CanManageSubjects) return ServiceResult<IReadOnlyList<CatalogPreviewItem>>.Forbidden();
            var existing = await _db.Subjects.AsNoTracking().Select(s => new { s.Code, s.Name }).ToListAsync();
            var activities = await _db.ActivityTypes.AsNoTracking().Where(t => t.IsSystem).ToDictionaryAsync(t => t.Code);
            var roomTypes = await _db.RoomTypes.AsNoTracking().Where(t => t.IsSystem).ToDictionaryAsync(t => t.Code);
            var items = Catalog.Select(c => new CatalogPreviewItem(c,
                    existing.Any(e => string.Equals(e.Code, c.Code, StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(e.Name, c.Name, StringComparison.OrdinalIgnoreCase)),
                    c.Activities.Where(activities.ContainsKey).Select(a => activities[a].Name).ToList(),
                    c.Rules.Where(r => roomTypes.ContainsKey(r.RoomType))
                        .Select(r => (roomTypes[r.RoomType].Name, roomTypes[r.RoomType].Color, r.Level, r.RequiresEquippedSeat,
                            r.Activity != null && activities.ContainsKey(r.Activity) ? activities[r.Activity].Name : null))
                        .ToList()))
                .ToList();
            return ServiceResult<IReadOnlyList<CatalogPreviewItem>>.Ok(items);
        }

        public async Task<ServiceResult<CatalogApplyResult>> ApplyAsync(IReadOnlyCollection<string> codes)
        {
            if (!SubjectPermissions.For(_tenant).CanManageSubjects) return ServiceResult<CatalogApplyResult>.Forbidden();
            var chosen = Catalog.Where(c => codes.Contains(c.Code, StringComparer.OrdinalIgnoreCase)).ToList();
            if (chosen.Count == 0)
                return ServiceResult<CatalogApplyResult>.Fail(ServiceErrorKind.Validation, "Select at least one subject.");

            var institutionId = _tenant.InstitutionId!.Value;
            return await InstitutionTx.RunAsync(_db, institutionId, async () =>
            {
                _db.ChangeTracker.Clear(); // start from the database state, not from entities tracked earlier
                var existing = await _db.Subjects.Select(s => new { s.Code, s.Name, s.DisplayOrder }).ToListAsync();
                // Active system types only: an inactive type is left out (the subject falls back to Theory).
                var activities = await _db.ActivityTypes.AsNoTracking().Where(t => t.IsSystem && t.IsActive).ToDictionaryAsync(t => t.Code, t => t.Id);
                var roomTypes = await _db.RoomTypes.AsNoTracking().Where(t => t.IsSystem && t.IsActive).ToDictionaryAsync(t => t.Code, t => t.Id);
                if (!activities.ContainsKey(ActivityType.Theory))
                    return ServiceResult<CatalogApplyResult>.Fail(ServiceErrorKind.Conflict, "The default activity type is not available.");

                var order = existing.Count == 0 ? 0 : existing.Max(e => e.DisplayOrder);
                var now = DateTime.UtcNow;
                int created = 0, skipped = 0;
                foreach (var c in chosen)
                {
                    if (existing.Any(e => string.Equals(e.Code, c.Code, StringComparison.OrdinalIgnoreCase)
                                          || string.Equals(e.Name, c.Name, StringComparison.OrdinalIgnoreCase)))
                    {
                        skipped++;
                        continue;
                    }
                    var activityIds = c.Activities.Where(activities.ContainsKey).Select(a => activities[a]).ToList();
                    if (activityIds.Count == 0) activityIds.Add(activities[ActivityType.Theory]);
                    order = Math.Min(order + 10, Data.Configurations.Subjects.SubjectLimits.MaxDisplayOrder);
                    var subject = new Subject
                    {
                        InstitutionId = institutionId, Code = c.Code, Name = c.Name, Abbreviation = c.Abbreviation,
                        DifficultyLevel = c.Difficulty, Color = c.Color, DisplayOrder = order, IsActive = true,
                        CreatedAt = now, CreatedByUserId = _tenant.UserId
                    };
                    foreach (var id in activityIds)
                        subject.ActivityTypes.Add(new SubjectActivityType
                        {
                            InstitutionId = institutionId, ActivityTypeId = id, CreatedAt = now, CreatedByUserId = _tenant.UserId
                        });
                    foreach (var r in c.Rules)
                    {
                        if (!roomTypes.TryGetValue(r.RoomType, out var roomTypeId)) continue;
                        int? activityId = null;
                        if (r.Activity != null)
                        {
                            if (!activities.TryGetValue(r.Activity, out var a) || !activityIds.Contains(a)) continue;
                            activityId = a;
                        }
                        subject.RoomRequirements.Add(new SubjectRoomRequirement
                        {
                            InstitutionId = institutionId, ActivityTypeId = activityId, RoomTypeId = roomTypeId, Level = r.Level,
                            RequiresEquippedSeat = r.RequiresEquippedSeat, CreatedAt = now, CreatedByUserId = _tenant.UserId
                        });
                    }
                    _db.Subjects.Add(subject);
                    created++;
                }
                // Subjects first: the activity rules reference the subject-activity association (no navigation between them).
                await _db.SaveChangesAsync();
                return ServiceResult<CatalogApplyResult>.Ok(new CatalogApplyResult(created, skipped));
            }, InstitutionTx.Conflict<CatalogApplyResult>);
        }
    }
}
