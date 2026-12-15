using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.Subjects;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Subjects;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Subjects
{
    public sealed record MatrixColumn(int RoomTypeId, string Code, string Name, string Color, bool IsSystem);

    public sealed record MatrixCell(int RoomTypeId, RoomRequirementLevel Level, bool RequiresEquippedSeat);

    /// <summary>
    /// One row of the matrix. ActivityTypeId null = general rules of the subject. An activity row without rules of
    /// its own inherits the general rules (Inherited = true, Cells = the general cells).
    /// </summary>
    public sealed record MatrixRow(
        int? ActivityTypeId, string? ActivityName, string? ActivityAbbreviation, bool ActivityActive, bool Inherited,
        IReadOnlyList<MatrixCell> Cells, IReadOnlyList<MatrixCell> HiddenCells);

    public sealed record MatrixSubject(
        int Id, string Code, string Name, string Abbreviation, string Color, bool IsActive, IReadOnlyList<MatrixRow> Rows);

    public sealed record CompatibilityMatrix(IReadOnlyList<MatrixColumn> Columns, IReadOnlyList<MatrixSubject> Subjects);

    /// <summary>Outcome of a matrix save: errors by row key ("subjectId-activityTypeId" or "subjectId-g").</summary>
    public sealed record CompatibilitySaveResult(ServiceResult Result, IReadOnlyDictionary<string, string> RowErrors)
    {
        public bool Succeeded => Result.Succeeded;
    }

    public interface ISubjectCompatibilityService
    {
        SubjectPermissions Permissions { get; }

        /// <summary>Columns: active room types (system types in their usual order, then own types). Rows: the subjects with their general and activity rows.</summary>
        Task<ServiceResult<CompatibilityMatrix>> GetMatrixAsync();

        /// <summary>
        /// Saves the changed rows in one transaction (all or nothing). Each row replaces the rules of the room types it
        /// lists; a row that inherits, or an activity row left without rules, falls back to the general rules.
        /// </summary>
        Task<CompatibilitySaveResult> SaveAsync(CompatibilitySaveInput input);
    }

    public class SubjectCompatibilityService : ISubjectCompatibilityService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public SubjectCompatibilityService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        public SubjectPermissions Permissions => SubjectPermissions.For(_tenant);

        public async Task<ServiceResult<CompatibilityMatrix>> GetMatrixAsync()
        {
            if (!Permissions.CanView) return ServiceResult<CompatibilityMatrix>.Forbidden();
            var columns = await _db.RoomTypes.AsNoTracking().Where(t => t.IsActive)
                .OrderByDescending(t => t.IsSystem).ThenBy(t => t.IsSystem ? t.Id : 0).ThenBy(t => t.Name)
                .Select(t => new MatrixColumn(t.Id, t.Code, t.Name, t.Color, t.IsSystem))
                .ToListAsync();
            var shown = columns.Select(c => c.RoomTypeId).ToHashSet();

            var subjects = await _db.Subjects.AsNoTracking()
                .Include(s => s.ActivityTypes).ThenInclude(a => a.ActivityType)
                .Include(s => s.RoomRequirements)
                .OrderBy(s => s.DisplayOrder).ThenBy(s => s.Name)
                .ToListAsync();

            var result = subjects.Select(s =>
            {
                MatrixRow Row(int? activityTypeId, ActivityType? type)
                {
                    var own = s.RoomRequirements.Where(r => r.ActivityTypeId == activityTypeId).ToList();
                    var inherited = activityTypeId != null && own.Count == 0;
                    var rules = inherited ? s.RoomRequirements.Where(r => r.ActivityTypeId == null).ToList() : own;
                    var cells = rules.Select(r => new MatrixCell(r.RoomTypeId, r.Level, r.RequiresEquippedSeat)).ToList();
                    return new MatrixRow(activityTypeId, type?.Name, type?.Abbreviation, type?.IsActive ?? true, inherited,
                        cells.Where(c => shown.Contains(c.RoomTypeId)).ToList(), cells.Where(c => !shown.Contains(c.RoomTypeId)).ToList());
                }

                var rows = new List<MatrixRow> { Row(null, null) };
                rows.AddRange(s.ActivityTypes.Select(a => a.ActivityType!)
                    .OrderBy(t => t.DisplayOrder).ThenBy(t => t.Name)
                    .Select(t => Row(t.Id, t)));
                return new MatrixSubject(s.Id, s.Code, s.Name, s.Abbreviation, s.Color, s.IsActive, rows);
            }).ToList();
            return ServiceResult<CompatibilityMatrix>.Ok(new CompatibilityMatrix(columns, result));
        }

        public async Task<CompatibilitySaveResult> SaveAsync(CompatibilitySaveInput input)
        {
            var errors = new Dictionary<string, string>();
            if (!Permissions.CanManageCompatibility) return new CompatibilitySaveResult(ServiceResult.Forbidden(), errors);
            var rows = input.Rows ?? new List<CompatibilityRowInput>();
            if (rows.Count == 0) return new CompatibilitySaveResult(ServiceResult.Ok(), errors);

            var institutionId = _tenant.InstitutionId!.Value;
            var result = await InstitutionTx.RunAsync(_db, institutionId, async () =>
            {
                _db.ChangeTracker.Clear(); // start from the database state, not from entities tracked earlier
                var subjectIds = rows.Select(r => r.SubjectId).Distinct().ToList();
                var subjects = await _db.Subjects
                    .Include(s => s.ActivityTypes)
                    .Include(s => s.RoomRequirements)
                    .Where(s => subjectIds.Contains(s.Id))
                    .ToDictionaryAsync(s => s.Id);
                // Visible room types (system + own); new rules only on active ones.
                var roomTypes = await _db.RoomTypes.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.IsActive);
                var now = DateTime.UtcNow;

                foreach (var row in rows)
                {
                    var key = row.Key;
                    if (errors.ContainsKey(key)) continue;
                    if (rows.Count(r => r.Key == key) > 1) { errors[key] = "The row was sent twice."; continue; }
                    if (!subjects.TryGetValue(row.SubjectId, out var subject)) { errors[key] = "The requested item was not found."; continue; }
                    if (row.ActivityTypeId != null && subject.ActivityTypes.All(a => a.ActivityTypeId != row.ActivityTypeId))
                    {
                        errors[key] = "The activity type is not associated with the subject.";
                        continue;
                    }

                    var current = subject.RoomRequirements.Where(r => r.ActivityTypeId == row.ActivityTypeId).ToList();
                    if (row.Inherit)
                    {
                        if (row.ActivityTypeId == null) { errors[key] = "Only the rules of an activity can be inherited."; continue; }
                        _db.SubjectRoomRequirements.RemoveRange(current);
                        continue;
                    }

                    var listed = (row.RoomTypeIds ?? new List<int>()).ToHashSet();
                    var posted = (row.Rules ?? new List<CompatibilityRuleInput>()).ToList();
                    if (listed.Any(id => !roomTypes.ContainsKey(id)) || posted.Any(r => !listed.Contains(r.RoomTypeId)))
                    {
                        errors[key] = "Choose the room types from the list.";
                        continue;
                    }
                    if (posted.Any(r => !roomTypes[r.RoomTypeId] && current.All(c => c.RoomTypeId != r.RoomTypeId)))
                    {
                        errors[key] = "Inactive room types cannot receive new rules.";
                        continue;
                    }

                    var kept = current.Where(r => !listed.Contains(r.RoomTypeId))
                        .Select(r => new RoomRule(r.RoomTypeId, r.Level, r.RequiresEquippedSeat));
                    var merged = kept.Concat(posted.Select(r => new RoomRule(r.RoomTypeId, (RoomRequirementLevel)r.Level, r.RequiresEquippedSeat))).ToList();
                    var problem = RoomCompatibility.ValidateSet(merged);
                    if (problem != null) { errors[key] = problem; continue; }

                    foreach (var rule in current.Where(r => listed.Contains(r.RoomTypeId)))
                    {
                        var wanted = posted.FirstOrDefault(p => p.RoomTypeId == rule.RoomTypeId);
                        if (wanted == null)
                        {
                            _db.SubjectRoomRequirements.Remove(rule);
                        }
                        else if (rule.Level != (RoomRequirementLevel)wanted.Level || rule.RequiresEquippedSeat != wanted.RequiresEquippedSeat)
                        {
                            rule.Level = (RoomRequirementLevel)wanted.Level;
                            rule.RequiresEquippedSeat = wanted.RequiresEquippedSeat;
                            rule.UpdatedAt = now;
                            rule.UpdatedByUserId = _tenant.UserId;
                        }
                    }
                    foreach (var wanted in posted.Where(p => current.All(c => c.RoomTypeId != p.RoomTypeId)))
                        _db.SubjectRoomRequirements.Add(new SubjectRoomRequirement
                        {
                            InstitutionId = institutionId, SubjectId = subject.Id, ActivityTypeId = row.ActivityTypeId,
                            RoomTypeId = wanted.RoomTypeId, Level = (RoomRequirementLevel)wanted.Level,
                            RequiresEquippedSeat = wanted.RequiresEquippedSeat, CreatedAt = now, CreatedByUserId = _tenant.UserId
                        });
                }

                if (errors.Count > 0)
                    return ServiceResult.Fail(ServiceErrorKind.Validation, "Some rows could not be saved. Correct the highlighted rows and try again.");
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, InstitutionTx.Conflict);
            return new CompatibilitySaveResult(result, errors);
        }
    }
}
