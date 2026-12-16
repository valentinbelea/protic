using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.Structure;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.Structure;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Structure
{
    /// <summary>
    /// Education cycles and their grade levels (years of study). The levels are generated from the interval of the
    /// cycle; when the interval changes the missing levels are added, the existing ones keep their ids and the levels
    /// left outside are never deleted automatically (they may be deactivated).
    /// </summary>
    public interface IEducationCycleService
    {
        StructurePermissions Permissions { get; }

        Task<ServiceResult<IReadOnlyList<EducationCycleListItem>>> ListAsync();
        Task<ServiceResult<EducationCycle>> GetAsync(int id);
        /// <summary>Effect of the interval on the levels: of the cycle <paramref name="id"/>, or of a new cycle.</summary>
        Task<ServiceResult<GradeRangePreview>> PreviewRangeAsync(int? id, int gradeFrom, int gradeTo);
        Task<ServiceResult<int>> CreateAsync(EducationCycleInput input);
        Task<ServiceResult<GradeRangePreview>> UpdateAsync(int id, EducationCycleInput input, byte[]? rowVersion);
        /// <summary>The levels keep their own state; a level is available only while its cycle is active too.</summary>
        Task<ServiceResult> SetActiveAsync(int id, bool isActive);
        /// <summary>Deletes the cycle with its levels; refused by the database once classes use them.</summary>
        Task<ServiceResult> DeleteAsync(int id);

        Task<ServiceResult<GradeLevel>> GetLevelAsync(int id);
        Task<ServiceResult> UpdateLevelAsync(int id, GradeLevelInput input, byte[]? rowVersion);
        Task<ServiceResult> SetLevelActiveAsync(int id, bool isActive);
        /// <summary>Only a level outside the interval of its cycle (inside it, deactivate it instead).</summary>
        Task<ServiceResult> DeleteLevelAsync(int id);
    }

    public class EducationCycleService : StructureServiceBase, IEducationCycleService
    {
        public EducationCycleService(ApplicationDbContext db, ITenantContext tenant) : base(db, tenant) { }

        public async Task<ServiceResult<IReadOnlyList<EducationCycleListItem>>> ListAsync()
        {
            if (!Permissions.CanView) return ServiceResult<IReadOnlyList<EducationCycleListItem>>.Forbidden();
            var cycles = await Db.EducationCycles.AsNoTracking()
                .Include(c => c.GradeLevels)
                .OrderBy(c => c.DisplayOrder).ThenBy(c => c.GradeFrom).ThenBy(c => c.Name)
                .ToListAsync();
            var tracks = await Db.EducationTrackCycles.AsNoTracking()
                .OrderBy(l => l.EducationTrack!.DisplayOrder).ThenBy(l => l.EducationTrack!.Name)
                .Select(l => new { l.EducationCycleId, l.EducationTrack!.Name })
                .ToListAsync();
            var items = cycles.Select(c => new EducationCycleListItem(
                    c.Id, c.Code, c.Name, c.GradeFrom, c.GradeTo, c.DisplayOrder, c.Color, c.IsActive,
                    c.GradeLevels.OrderBy(l => l.DisplayOrder).ThenBy(l => l.GradeNumber).Select(l => ToItem(l, c)).ToList(),
                    tracks.Where(t => t.EducationCycleId == c.Id).Select(t => t.Name).ToList()))
                .ToList();
            return ServiceResult<IReadOnlyList<EducationCycleListItem>>.Ok(items);
        }

        public async Task<ServiceResult<EducationCycle>> GetAsync(int id)
        {
            if (!Permissions.CanView) return ServiceResult<EducationCycle>.Forbidden();
            var cycle = await Db.EducationCycles.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
            return cycle == null ? ServiceResult<EducationCycle>.NotFound() : ServiceResult<EducationCycle>.Ok(cycle);
        }

        public async Task<ServiceResult<GradeRangePreview>> PreviewRangeAsync(int? id, int gradeFrom, int gradeTo)
        {
            if (!Permissions.CanView) return ServiceResult<GradeRangePreview>.Forbidden();
            var invalid = CheckRange(gradeFrom, gradeTo);
            if (invalid != null) return ServiceResult<GradeRangePreview>.From(invalid);
            if (id == null)
                return ServiceResult<GradeRangePreview>.Ok(Preview(null, (byte)gradeFrom, (byte)gradeTo));
            var cycle = await Db.EducationCycles.AsNoTracking().Include(c => c.GradeLevels).FirstOrDefaultAsync(c => c.Id == id);
            return cycle == null
                ? ServiceResult<GradeRangePreview>.NotFound()
                : ServiceResult<GradeRangePreview>.Ok(Preview(cycle, (byte)gradeFrom, (byte)gradeTo));
        }

        public async Task<ServiceResult<int>> CreateAsync(EducationCycleInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<int>.Forbidden();
            input.Normalize();
            var invalid = CheckRange(input.GradeFrom, input.GradeTo);
            if (invalid != null) return ServiceResult<int>.From(invalid);
            return await InTx(async () =>
            {
                var duplicate = await CheckUniqueAsync(null, input);
                if (duplicate != null) return ServiceResult<int>.From(duplicate);
                var cycle = new EducationCycle();
                Created(cycle, input.DisplayOrder, await NextOrderAsync(Db.EducationCycles));
                Apply(input, cycle);
                for (var grade = cycle.GradeFrom; grade <= cycle.GradeTo; grade++)
                    cycle.GradeLevels.Add(NewLevel(grade, InstitutionId, Tenant.UserId));
                Db.EducationCycles.Add(cycle);
                await Db.SaveChangesAsync();
                return ServiceResult<int>.Ok(cycle.Id);
            }, InstitutionTx.Conflict<int>);
        }

        public async Task<ServiceResult<GradeRangePreview>> UpdateAsync(int id, EducationCycleInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManage) return ServiceResult<GradeRangePreview>.Forbidden();
            input.Normalize();
            var invalid = CheckRange(input.GradeFrom, input.GradeTo);
            if (invalid != null) return ServiceResult<GradeRangePreview>.From(invalid);
            return await InTx(async () =>
            {
                var cycle = await Db.EducationCycles.Include(c => c.GradeLevels).FirstOrDefaultAsync(c => c.Id == id);
                if (cycle == null) return ServiceResult<GradeRangePreview>.NotFound();
                if (Stale(rowVersion, cycle)) return InstitutionTx.Conflict<GradeRangePreview>();
                var duplicate = await CheckUniqueAsync(id, input);
                if (duplicate != null) return ServiceResult<GradeRangePreview>.From(duplicate);

                var preview = Preview(cycle, (byte)input.GradeFrom!.Value, (byte)input.GradeTo!.Value);
                Apply(input, cycle);
                if (input.DisplayOrder != null) cycle.DisplayOrder = input.DisplayOrder.Value;
                Updated(cycle);

                // Existing levels keep their ids; only the missing ones are added.
                foreach (var grade in preview.Added) cycle.GradeLevels.Add(NewLevel(grade, InstitutionId, Tenant.UserId));
                foreach (var level in cycle.GradeLevels)
                {
                    var reactivate = preview.Reactivated.Any(r => r.Id == level.Id);
                    var deactivate = input.DeactivateOutside && preview.Outside.Any(o => o.Id == level.Id && o.IsActive);
                    if (!reactivate && !deactivate) continue;
                    level.IsActive = reactivate;
                    Updated(level);
                }
                await Db.SaveChangesAsync();
                return ServiceResult<GradeRangePreview>.Ok(preview);
            }, InstitutionTx.Conflict<GradeRangePreview>);
        }

        public async Task<ServiceResult> SetActiveAsync(int id, bool isActive)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            var count = await SetActiveAsync(Db.EducationCycles.Where(c => c.Id == id), isActive);
            return count == 0 ? ServiceResult.NotFound() : ServiceResult.Ok();
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            var cycle = await Db.EducationCycles.FirstOrDefaultAsync(c => c.Id == id);
            if (cycle == null) return ServiceResult.NotFound();
            // Levels and links to tracks go with the cycle (cascade); later dependants (classes) restrict it.
            return await RemoveAsync(cycle);
        }

        public async Task<ServiceResult<GradeLevel>> GetLevelAsync(int id)
        {
            if (!Permissions.CanView) return ServiceResult<GradeLevel>.Forbidden();
            var level = await Db.GradeLevels.AsNoTracking().Include(l => l.EducationCycle).FirstOrDefaultAsync(l => l.Id == id);
            return level == null ? ServiceResult<GradeLevel>.NotFound() : ServiceResult<GradeLevel>.Ok(level);
        }

        public async Task<ServiceResult> UpdateLevelAsync(int id, GradeLevelInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            input.Normalize();
            var level = await Db.GradeLevels.FirstOrDefaultAsync(l => l.Id == id);
            if (level == null) return ServiceResult.NotFound();
            if (Stale(rowVersion, level)) return InstitutionTx.Conflict();
            var renamed = level.ShortName != input.ShortName;
            level.DisplayName = input.DisplayName;
            level.ShortName = input.ShortName;
            level.DisplayOrder = input.DisplayOrder!.Value;
            Updated(level);
            try
            {
                await Db.SaveChangesAsync();
                // The names of the classes ("IX A") follow the short name of the level (closed years stay as they were).
                if (renamed)
                    await Db.StudentClasses
                        .Where(c => c.GradeLevelId == id && c.SchoolYear!.Status != Models.SchoolYears.SchoolYearStatus.Closed)
                        .ExecuteUpdateAsync(u => u.SetProperty(c => c.DisplayName, c => input.ShortName + " " + c.Suffix));
            }
            catch (DbUpdateConcurrencyException)
            {
                Db.ChangeTracker.Clear();
                return InstitutionTx.Conflict();
            }
            return ServiceResult.Ok();
        }

        public async Task<ServiceResult> SetLevelActiveAsync(int id, bool isActive)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            var level = await Db.GradeLevels.AsNoTracking().Include(l => l.EducationCycle).FirstOrDefaultAsync(l => l.Id == id);
            if (level == null) return ServiceResult.NotFound();
            if (isActive && !InRange(level.GradeNumber, level.EducationCycle!))
                return ServiceResult.Fail(ServiceErrorKind.Conflict,
                    "The level is outside the interval of its cycle. Extend the interval of the cycle to use it again.");
            if (!isActive && await Db.StudentClasses.AnyAsync(c => c.GradeLevelId == id && c.IsActive
                    && c.SchoolYear!.Status != Models.SchoolYears.SchoolYearStatus.Closed))
                return ServiceResult.Fail(ServiceErrorKind.Conflict,
                    "The level has active classes in an open school year. Deactivate or move the classes first (Timetable › Classes and groups).");
            await SetActiveAsync(Db.GradeLevels.Where(l => l.Id == id), isActive);
            return ServiceResult.Ok();
        }

        public async Task<ServiceResult> DeleteLevelAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            var level = await Db.GradeLevels.Include(l => l.EducationCycle).FirstOrDefaultAsync(l => l.Id == id);
            if (level == null) return ServiceResult.NotFound();
            if (InRange(level.GradeNumber, level.EducationCycle!))
                return ServiceResult.Fail(ServiceErrorKind.Conflict,
                    "Only the levels outside the interval of the cycle can be deleted. Deactivate the level instead.");
            return await RemoveAsync(level);
        }

        // ---- helpers ----

        internal static GradeRangePreview Preview(EducationCycle? cycle, byte from, byte to)
        {
            var levels = cycle?.GradeLevels ?? new List<GradeLevel>();
            var added = new List<byte>();
            for (var grade = from; grade <= to; grade++)
                if (levels.All(l => l.GradeNumber != grade)) added.Add(grade);
            var reactivated = levels
                .Where(l => !l.IsActive && l.GradeNumber >= from && l.GradeNumber <= to && !InRange(l.GradeNumber, cycle!))
                .OrderBy(l => l.GradeNumber).Select(l => ToItem(l, cycle!)).ToList();
            var outside = levels
                .Where(l => l.GradeNumber < from || l.GradeNumber > to)
                .OrderBy(l => l.GradeNumber).Select(l => ToItem(l, cycle!) with { InRange = false }).ToList();
            return new GradeRangePreview(from, to, added, reactivated, outside);
        }

        internal static GradeLevel NewLevel(byte grade, int institutionId, int? userId) => new()
        {
            InstitutionId = institutionId,
            CreatedByUserId = userId,
            GradeNumber = grade,
            DisplayName = GradeNames.DisplayName(grade),
            ShortName = GradeNames.ShortName(grade),
            DisplayOrder = (grade + 1) * OrderStep,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        private static bool InRange(byte grade, EducationCycle cycle) => grade >= cycle.GradeFrom && grade <= cycle.GradeTo;

        private static GradeLevelItem ToItem(GradeLevel l, EducationCycle c) =>
            new(l.Id, l.GradeNumber, l.DisplayName, l.ShortName, l.DisplayOrder, l.IsActive, InRange(l.GradeNumber, c));

        private static ServiceResult? CheckRange(int? from, int? to)
        {
            if (from is null or < GradeNames.MinGrade or > GradeNames.MaxGrade)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The grade must be between 0 and 14.", "GradeFrom");
            if (to is null or < GradeNames.MinGrade or > GradeNames.MaxGrade)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The grade must be between 0 and 14.", "GradeTo");
            if (from > to)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The last grade cannot be lower than the first one.", "GradeTo");
            return null;
        }

        private async Task<ServiceResult?> CheckUniqueAsync(int? id, EducationCycleInput input)
        {
            if (await Db.EducationCycles.AnyAsync(c => c.Id != id && c.Code == input.Code)) return DuplicateCode();
            if (await Db.EducationCycles.AnyAsync(c => c.Id != id && c.Name == input.Name)) return DuplicateName();
            return null;
        }

        private void Apply(EducationCycleInput input, EducationCycle cycle)
        {
            cycle.Code = input.Code;
            cycle.Name = input.Name;
            cycle.GradeFrom = (byte)input.GradeFrom!.Value;
            cycle.GradeTo = (byte)input.GradeTo!.Value;
            cycle.Color = input.Color;
        }
    }
}
