using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Models.Teachers;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Teachers;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Teachers
{
    public sealed record TeacherNormRow(
        int TeacherInstitutionId, string ShortCode, string DisplayName, string FullName, string Color, bool TeacherActive,
        bool HasSubjects, TeacherYearInput Values, bool HasSetting, string? RowVersion, bool IsOwn);

    public sealed record TeacherNormGrid(SchoolYearInfo Year, IReadOnlyList<TeacherNormRow> Rows, bool CanEdit)
    {
        public decimal TotalNormHours => Rows.Where(r => r.TeacherActive && r.Values.IsActive).Sum(r => r.Values.TeachingNormHours ?? 0);
    }

    /// <summary>Outcome of a grid save: errors by teacher (TeacherInstitutionId as text), then by field.</summary>
    public sealed record TeacherNormsSaveResult(ServiceResult Result, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> RowErrors)
    {
        public bool Succeeded => Result.Succeeded;
    }

    public enum CopyState
    {
        /// <summary>No settings in the target year: they will be created.</summary>
        New,
        /// <summary>Different settings in the target year: kept, unless overwriting is chosen.</summary>
        Different,
        /// <summary>Same values in both years.</summary>
        Same,
        /// <summary>No settings in the source year.</summary>
        NoSource
    }

    public sealed record TeacherCopyRow(
        int TeacherInstitutionId, string ShortCode, string DisplayName, bool TeacherActive,
        TeacherYearInput? Source, TeacherYearInput? Target, CopyState State, string? Problem);

    public sealed record TeacherCopyPreview(SchoolYearInfo Target, IReadOnlyList<SchoolYearInfo> Sources, SchoolYearInfo? Source, IReadOnlyList<TeacherCopyRow> Rows);

    public sealed record TeacherCopyOutcome(int Created, int Overwritten, int Skipped, int Invalid);

    public interface ITeacherNormService
    {
        TeacherPermissions Permissions { get; }

        /// <summary>The settings of all the teachers for the year; a teacher without the full view sees only their own row.</summary>
        Task<ServiceResult<TeacherNormGrid>> GetGridAsync(int yearId);

        /// <summary>
        /// Saves the changed rows in one transaction (all or nothing). A row left without any value removes the settings
        /// of the year ("not specified").
        /// </summary>
        Task<TeacherNormsSaveResult> SaveGridAsync(TeacherNormsSaveInput input);

        /// <summary>Settings of a previous year (default: the latest year before the target) next to those of the target year.</summary>
        Task<ServiceResult<TeacherCopyPreview>> PreviewCopyAsync(int targetYearId, int? sourceYearId);

        /// <summary>
        /// Copies the settings of the selected teachers. Existing settings of the target year are kept, unless
        /// overwriting is chosen and confirmed. Teachers, subjects, availabilities and assignments are never copied.
        /// </summary>
        Task<ServiceResult<TeacherCopyOutcome>> ApplyCopyAsync(int targetYearId, TeacherCopyInput input);
    }

    public class TeacherNormService : ITeacherNormService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public TeacherNormService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        public TeacherPermissions Permissions => TeacherPermissions.For(_tenant);

        private Task<SchoolYearInfo?> YearAsync(int id) =>
            _db.SchoolYears.AsNoTracking().Where(y => y.Id == id)
                .Select(y => new SchoolYearInfo(y.Id, y.Name, y.Status, y.WorkingDaysMask)).FirstOrDefaultAsync();

        public async Task<ServiceResult<TeacherNormGrid>> GetGridAsync(int yearId)
        {
            var p = Permissions;
            if (!p.CanView) return ServiceResult<TeacherNormGrid>.Forbidden();
            var year = await YearAsync(yearId);
            if (year == null) return ServiceResult<TeacherNormGrid>.NotFound();
            var userId = _tenant.UserId;
            var query = _db.TeacherInstitutions.AsNoTracking();
            // Without the full view: only the own record (a teacher with an associated account).
            if (!p.CanSeeAll) query = query.Where(t => userId != null && t.Teacher!.UserId == userId);
            var rows = await query
                .Include(t => t.Teacher)
                .Include(t => t.YearSettings.Where(s => s.SchoolYearId == yearId))
                .OrderBy(t => t.Teacher!.LastName).ThenBy(t => t.Teacher!.FirstName).ThenBy(t => t.ShortCode)
                .Select(t => new { t, HasSubjects = t.Subjects.Any(s => s.IsActive) })
                .ToListAsync();
            if (!p.CanSeeAll && rows.Count == 0) return ServiceResult<TeacherNormGrid>.Forbidden();
            return ServiceResult<TeacherNormGrid>.Ok(new TeacherNormGrid(year, rows.Select(x =>
            {
                var s = x.t.YearSettings.FirstOrDefault();
                return new TeacherNormRow(x.t.Id, x.t.ShortCode, x.t.DisplayName, x.t.Teacher!.FullName, x.t.Color, x.t.IsActive, x.HasSubjects,
                    TeacherYearRules.ToInput(s), s != null, s == null ? null : Convert.ToBase64String(s.RowVersion),
                    userId != null && x.t.Teacher.UserId == userId);
            }).ToList(), p.CanManage && !year.IsClosed));
        }

        public async Task<TeacherNormsSaveResult> SaveGridAsync(TeacherNormsSaveInput input)
        {
            var errors = new Dictionary<string, IReadOnlyDictionary<string, string>>();
            if (!Permissions.CanManage) return new TeacherNormsSaveResult(ServiceResult.Forbidden(), errors);
            var rows = input.Rows ?? new List<TeacherNormRowInput>();
            var institutionId = _tenant.InstitutionId!.Value;
            var result = await InstitutionTx.RunAsync(_db, institutionId, async () =>
            {
                _db.ChangeTracker.Clear(); // start from the database state, not from entities tracked earlier
                var year = await YearAsync(input.SchoolYearId);
                if (year == null) return ServiceResult.NotFound();
                if (year.IsClosed) return ServiceResult.Fail(ServiceErrorKind.Conflict, "A closed school year cannot be changed.");
                if (rows.Count == 0) return ServiceResult.Ok();

                var ids = rows.Select(r => r.TeacherInstitutionId).Distinct().ToList();
                var existing = await _db.TeacherInstitutions.Where(t => ids.Contains(t.Id)).Select(t => t.Id).ToListAsync();
                var settings = await _db.TeacherYearSettings
                    .Where(s => s.SchoolYearId == year.Id && ids.Contains(s.TeacherInstitutionId))
                    .ToDictionaryAsync(s => s.TeacherInstitutionId);
                var now = DateTime.UtcNow;
                var conflict = false;

                foreach (var row in rows)
                {
                    var key = row.TeacherInstitutionId.ToString();
                    if (errors.ContainsKey(key)) continue;
                    if (rows.Count(r => r.TeacherInstitutionId == row.TeacherInstitutionId) > 1) { errors[key] = One("", "The row was sent twice."); continue; }
                    if (!existing.Contains(row.TeacherInstitutionId)) { errors[key] = One("", "The requested item was not found."); continue; }
                    row.Normalize();
                    var problem = TeacherYearRules.Validate(row, year.WorkingDaysMask);
                    if (problem != null) { errors[key] = One(problem.Field, problem.MessageKey); continue; }

                    settings.TryGetValue(row.TeacherInstitutionId, out var setting);
                    // The row must still be the one the user edited.
                    var version = SchoolYearRowVersion(row.RowVersion);
                    if (setting == null ? version != null : version == null || !version.SequenceEqual(setting.RowVersion))
                    {
                        conflict = true;
                        errors[key] = One("", InstitutionTx.ChangedMeanwhile);
                        continue;
                    }
                    if (setting == null)
                    {
                        if (row.IsEmpty) continue;
                        setting = new TeacherYearSetting
                        {
                            InstitutionId = institutionId, TeacherInstitutionId = row.TeacherInstitutionId, SchoolYearId = year.Id,
                            CreatedAt = now, CreatedByUserId = _tenant.UserId
                        };
                        TeacherYearRules.Apply(row, setting);
                        _db.TeacherYearSettings.Add(setting);
                    }
                    else if (row.IsEmpty)
                    {
                        _db.TeacherYearSettings.Remove(setting);
                    }
                    else if (!TeacherYearRules.SameValues(setting, row))
                    {
                        TeacherYearRules.Apply(row, setting);
                        setting.UpdatedAt = now;
                        setting.UpdatedByUserId = _tenant.UserId;
                    }
                }

                if (errors.Count > 0)
                    return conflict
                        ? InstitutionTx.Conflict()
                        : ServiceResult.Fail(ServiceErrorKind.Validation, "Some rows could not be saved. Correct the highlighted cells and try again.");
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
            return new TeacherNormsSaveResult(result, errors);
        }

        private static IReadOnlyDictionary<string, string> One(string field, string message) => new Dictionary<string, string> { [field] = message };

        private static byte[]? SchoolYearRowVersion(string? value)
        {
            if (string.IsNullOrEmpty(value)) return null;
            try { return Convert.FromBase64String(value); }
            catch (FormatException) { return Array.Empty<byte>(); }
        }

        public async Task<ServiceResult<TeacherCopyPreview>> PreviewCopyAsync(int targetYearId, int? sourceYearId)
        {
            if (!Permissions.CanManage) return ServiceResult<TeacherCopyPreview>.Forbidden();
            var years = await _db.SchoolYears.AsNoTracking().OrderByDescending(y => y.StartDate)
                .Select(y => new { Info = new SchoolYearInfo(y.Id, y.Name, y.Status, y.WorkingDaysMask), y.StartDate }).ToListAsync();
            var target = years.FirstOrDefault(y => y.Info.Id == targetYearId);
            if (target == null) return ServiceResult<TeacherCopyPreview>.NotFound();
            var sources = years.Where(y => y.Info.Id != targetYearId).ToList();
            var source = sourceYearId == null
                ? (sources.FirstOrDefault(y => y.StartDate < target.StartDate) ?? sources.FirstOrDefault())
                : sources.FirstOrDefault(y => y.Info.Id == sourceYearId);
            if (sourceYearId != null && source == null) return ServiceResult<TeacherCopyPreview>.NotFound();

            var rows = new List<TeacherCopyRow>();
            if (source != null)
            {
                var data = await LoadCopyDataAsync(target.Info.Id, source.Info.Id);
                rows = data.Select(d => Row(d.Teacher, d.Source, d.Target, target.Info)).ToList();
            }
            return ServiceResult<TeacherCopyPreview>.Ok(new TeacherCopyPreview(target.Info, sources.Select(s => s.Info).ToList(), source?.Info, rows));
        }

        private sealed record CopyData(TeacherInstitution Teacher, TeacherYearSetting? Source, TeacherYearSetting? Target);

        private async Task<List<CopyData>> LoadCopyDataAsync(int targetYearId, int sourceYearId)
        {
            var teachers = await _db.TeacherInstitutions
                .Include(t => t.Teacher)
                .Include(t => t.YearSettings.Where(s => s.SchoolYearId == targetYearId || s.SchoolYearId == sourceYearId))
                .OrderBy(t => t.Teacher!.LastName).ThenBy(t => t.Teacher!.FirstName).ThenBy(t => t.ShortCode)
                .ToListAsync();
            return teachers.Select(t => new CopyData(t,
                t.YearSettings.FirstOrDefault(s => s.SchoolYearId == sourceYearId),
                t.YearSettings.FirstOrDefault(s => s.SchoolYearId == targetYearId))).ToList();
        }

        private static TeacherCopyRow Row(TeacherInstitution t, TeacherYearSetting? source, TeacherYearSetting? target, SchoolYearInfo targetYear)
        {
            var sourceValues = source == null ? null : TeacherYearRules.ToInput(source);
            var state = source == null ? CopyState.NoSource
                : target == null ? CopyState.New
                : TeacherYearRules.SameValues(target, sourceValues!) ? CopyState.Same : CopyState.Different;
            var problem = sourceValues == null ? null : TeacherYearRules.Validate(sourceValues, targetYear.WorkingDaysMask)?.MessageKey;
            return new TeacherCopyRow(t.Id, t.ShortCode, t.DisplayName, t.IsActive, sourceValues,
                target == null ? null : TeacherYearRules.ToInput(target), state, problem);
        }

        public async Task<ServiceResult<TeacherCopyOutcome>> ApplyCopyAsync(int targetYearId, TeacherCopyInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<TeacherCopyOutcome>.Forbidden();
            if (input.Overwrite && !input.ConfirmOverwrite)
                return ServiceResult<TeacherCopyOutcome>.Fail(ServiceErrorKind.Validation,
                    "Confirm that the existing settings of the target year are overwritten.", "ConfirmOverwrite");
            var selected = (input.Selected ?? new()).Distinct().ToList();
            if (selected.Count == 0)
                return ServiceResult<TeacherCopyOutcome>.Fail(ServiceErrorKind.Validation, "Select at least one teacher.", "Selected");
            var institutionId = _tenant.InstitutionId!.Value;
            return await InstitutionTx.RunAsync(_db, institutionId, async () =>
            {
                _db.ChangeTracker.Clear(); // start from the database state, not from entities tracked earlier
                var target = await YearAsync(targetYearId);
                var source = input.SourceYearId == targetYearId ? null : await YearAsync(input.SourceYearId);
                if (target == null || source == null) return ServiceResult<TeacherCopyOutcome>.NotFound();
                if (target.IsClosed)
                    return ServiceResult<TeacherCopyOutcome>.Fail(ServiceErrorKind.Conflict, "A closed school year cannot be changed.");

                var now = DateTime.UtcNow;
                int created = 0, overwritten = 0, skipped = 0, invalid = 0;
                foreach (var d in (await LoadCopyDataAsync(target.Id, source.Id)).Where(d => selected.Contains(d.Teacher.Id)))
                {
                    if (d.Source == null) { skipped++; continue; }
                    var values = TeacherYearRules.ToInput(d.Source);
                    if (TeacherYearRules.Validate(values, target.WorkingDaysMask) != null) { invalid++; continue; }
                    if (d.Target == null)
                    {
                        var setting = new TeacherYearSetting
                        {
                            InstitutionId = institutionId, TeacherInstitutionId = d.Teacher.Id, SchoolYearId = target.Id,
                            CreatedAt = now, CreatedByUserId = _tenant.UserId
                        };
                        TeacherYearRules.Apply(values, setting);
                        _db.TeacherYearSettings.Add(setting);
                        created++;
                    }
                    else if (input.Overwrite && !TeacherYearRules.SameValues(d.Target, values))
                    {
                        TeacherYearRules.Apply(values, d.Target);
                        d.Target.UpdatedAt = now;
                        d.Target.UpdatedByUserId = _tenant.UserId;
                        overwritten++;
                    }
                    else skipped++;
                }
                await _db.SaveChangesAsync();
                return ServiceResult<TeacherCopyOutcome>.Ok(new TeacherCopyOutcome(created, overwritten, skipped, invalid));
            }, InstitutionTx.Conflict<TeacherCopyOutcome>);
        }
    }
}
