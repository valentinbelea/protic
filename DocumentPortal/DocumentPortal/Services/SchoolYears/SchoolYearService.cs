using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Models.SchoolYears;
using DocumentPortal.Services.Institutions;
using DocumentPortal.Services.Tenancy;
using DocumentPortal.ViewModels.SchoolYears;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.SchoolYears
{
    public interface ISchoolYearService
    {
        /// <summary>Rights of the current user in the active institution.</summary>
        SchoolYearPermissions Permissions { get; }

        /// <summary>Years of the active institution, most recent first.</summary>
        Task<ServiceResult<IReadOnlyList<SchoolYearListItem>>> ListAsync();
        Task<ServiceResult<SchoolYear>> GetAsync(int id);
        Task<ServiceResult<int>> CreateAsync(SchoolYearInput input);
        Task<ServiceResult> UpdateAsync(int id, SchoolYearInput input, byte[]? rowVersion);
        /// <summary>Makes the year the current one of the institution (the previous current year is unset in the same transaction).</summary>
        Task<ServiceResult> SetCurrentAsync(int id);
        Task<ServiceResult> ActivateAsync(int id);
        /// <summary>Closed years are read only and cannot be current.</summary>
        Task<ServiceResult> CloseAsync(int id);
        Task<ServiceResult> ReopenAsync(int id);
        /// <summary>Physical delete, only for years without calendar periods or other associated data.</summary>
        Task<ServiceResult> DeleteAsync(int id);
    }

    public sealed record SchoolYearListItem(
        int Id, string Name, DateOnly StartDate, DateOnly EndDate, bool IsCurrent, SchoolYearStatus Status,
        byte WorkingDaysMask, WeekMode WeekMode, DateOnly? WeekAReferenceDate, int PeriodCount, bool IsReferenced)
    {
        public bool CanDelete => PeriodCount == 0 && !IsCurrent && !IsReferenced;
    }

    public class SchoolYearService : ISchoolYearService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public SchoolYearService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        public SchoolYearPermissions Permissions => SchoolYearPermissions.For(_tenant);

        public async Task<ServiceResult<IReadOnlyList<SchoolYearListItem>>> ListAsync()
        {
            if (!Permissions.CanView) return ServiceResult<IReadOnlyList<SchoolYearListItem>>.Forbidden();

            // The institution filter limits the query to the active institution.
            var items = await _db.SchoolYears.AsNoTracking()
                .OrderByDescending(y => y.StartDate)
                .Select(y => new SchoolYearListItem(
                    y.Id, y.Name, y.StartDate, y.EndDate, y.IsCurrent, y.Status, y.WorkingDaysMask, y.WeekMode,
                    y.WeekAReferenceDate, y.Periods.Count(),
                    _db.SchoolYears.Any(o => o.CopiedFromSchoolYearId == y.Id)
                    || _db.TeacherYearSettings.Any(s => s.SchoolYearId == y.Id)
                    || _db.Shifts.Any(s => s.SchoolYearId == y.Id)))
                .ToListAsync();
            return ServiceResult<IReadOnlyList<SchoolYearListItem>>.Ok(items);
        }

        public async Task<ServiceResult<SchoolYear>> GetAsync(int id)
        {
            if (!Permissions.CanView) return ServiceResult<SchoolYear>.Forbidden();
            var year = await _db.SchoolYears.AsNoTracking().FirstOrDefaultAsync(y => y.Id == id);
            return year == null ? ServiceResult<SchoolYear>.NotFound() : ServiceResult<SchoolYear>.Ok(year);
        }

        public async Task<ServiceResult<int>> CreateAsync(SchoolYearInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<int>.Forbidden();
            input.Normalize();
            var invalid = ValidateInput(input);
            if (invalid != null) return ServiceResult<int>.From(invalid);

            var institutionId = _tenant.InstitutionId!.Value;
            return await InTransactionAsync(async () =>
            {
                await LockInstitutionAsync(institutionId);
                var conflict = await CheckConflictsAsync(null, input);
                if (conflict != null) return ServiceResult<int>.From(conflict);

                var year = new SchoolYear
                {
                    // Always the active institution, never a value posted by the browser.
                    InstitutionId = institutionId,
                    Status = SchoolYearStatus.Draft,
                    CreatedAt = DateTime.UtcNow,
                    CreatedByUserId = _tenant.UserId
                };
                Apply(input, year);
                _db.SchoolYears.Add(year);
                await _db.SaveChangesAsync();
                return ServiceResult<int>.Ok(year.Id);
            });
        }

        public async Task<ServiceResult> UpdateAsync(int id, SchoolYearInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            input.Normalize();
            var invalid = ValidateInput(input);
            if (invalid != null) return invalid;

            var institutionId = _tenant.InstitutionId!.Value;
            return await InTransactionAsync(async () =>
            {
                await LockInstitutionAsync(institutionId);
                // Locked like the period changes (CalendarPeriodService), so periods cannot be added
                // outside the new interval while it is being checked.
                var year = await _db.SchoolYears
                    .FromSqlInterpolated($"SELECT * FROM [SchoolYears] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}")
                    .FirstOrDefaultAsync();
                if (year == null) return ServiceResult.NotFound();
                if (year.Status == SchoolYearStatus.Closed)
                    return ServiceResult.Fail(ServiceErrorKind.Conflict, "A closed school year cannot be changed.");
                if (rowVersion != null && !rowVersion.SequenceEqual(year.RowVersion))
                    return ServiceResult.Fail(ServiceErrorKind.Conflict, ChangedMeanwhile);

                var conflict = await CheckConflictsAsync(id, input);
                if (conflict != null) return conflict;

                // The interval and the working days must still hold every period of the year.
                var periods = await _db.CalendarPeriods.AsNoTracking().Where(p => p.SchoolYearId == id).ToListAsync();
                if (periods.Any(p => p.StartDate < input.StartDate || p.EndDate > input.EndDate))
                    return ServiceResult.Fail(ServiceErrorKind.Validation,
                        "Some calendar periods are outside the new interval. Change or delete them first.", "StartDate");
                var mask = input.WorkingDaysMask();
                if (periods.Any(p => p.ActsAsDayOfWeek != null
                                     && !WorkingDays.Contains(mask, WorkingDays.FromIsoNumber(p.ActsAsDayOfWeek.Value))))
                    return ServiceResult.Fail(ServiceErrorKind.Validation,
                        "A recovery day follows the timetable of a day that would no longer be a working day.", "WorkingDays");

                Apply(input, year);
                year.UpdatedAt = DateTime.UtcNow;
                year.UpdatedByUserId = _tenant.UserId;
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            });
        }

        public async Task<ServiceResult> SetCurrentAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            var institutionId = _tenant.InstitutionId!.Value;

            return await InTransactionAsync(async () =>
            {
                await LockInstitutionAsync(institutionId);
                var year = await _db.SchoolYears.AsNoTracking().FirstOrDefaultAsync(y => y.Id == id);
                if (year == null) return ServiceResult.NotFound();
                if (year.Status == SchoolYearStatus.Closed)
                    return ServiceResult.Fail(ServiceErrorKind.Conflict, "A closed school year cannot be the current year.");
                if (year.IsCurrent) return ServiceResult.Ok();

                var now = DateTime.UtcNow;
                var userId = _tenant.UserId;
                // Unset first: the filtered unique index allows a single current year per institution.
                await _db.SchoolYears
                    .Where(y => y.IsCurrent && y.Id != id)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(y => y.IsCurrent, false)
                        .SetProperty(y => y.UpdatedAt, now)
                        .SetProperty(y => y.UpdatedByUserId, userId));
                var changed = await _db.SchoolYears
                    .Where(y => y.Id == id && y.Status != SchoolYearStatus.Closed)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(y => y.IsCurrent, true)
                        .SetProperty(y => y.UpdatedAt, now)
                        .SetProperty(y => y.UpdatedByUserId, userId));
                if (changed != 1) return ServiceResult.Fail(ServiceErrorKind.Conflict, ChangedMeanwhile);
                return ServiceResult.Ok();
            });
        }

        public Task<ServiceResult> ActivateAsync(int id) =>
            ChangeStatusAsync(id, Permissions.CanActivate, SchoolYearStatus.Draft, SchoolYearStatus.Active,
                "Only school years being configured can be activated.");

        public Task<ServiceResult> CloseAsync(int id) =>
            ChangeStatusAsync(id, Permissions.CanCloseOrReopen, SchoolYearStatus.Active, SchoolYearStatus.Closed,
                "Only active school years can be closed.");

        public Task<ServiceResult> ReopenAsync(int id) =>
            ChangeStatusAsync(id, Permissions.CanCloseOrReopen, SchoolYearStatus.Closed, SchoolYearStatus.Active,
                "Only closed school years can be reopened.");

        private async Task<ServiceResult> ChangeStatusAsync(int id, bool allowed, SchoolYearStatus from, SchoolYearStatus to, string wrongStatusKey)
        {
            if (!allowed) return ServiceResult.Forbidden();
            var year = await _db.SchoolYears.AsNoTracking().FirstOrDefaultAsync(y => y.Id == id);
            if (year == null) return ServiceResult.NotFound();
            if (year.Status == to) return ServiceResult.Ok();
            if (year.Status != from) return ServiceResult.Fail(ServiceErrorKind.Conflict, wrongStatusKey);
            if (to == SchoolYearStatus.Closed && year.IsCurrent)
                return ServiceResult.Fail(ServiceErrorKind.Conflict,
                    "The current school year cannot be closed. Make another year current first.");

            // Conditional update: two concurrent transitions cannot both succeed.
            var now = DateTime.UtcNow;
            var changed = await _db.SchoolYears
                .Where(y => y.Id == id && y.Status == from && (to != SchoolYearStatus.Closed || !y.IsCurrent))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(y => y.Status, to)
                    .SetProperty(y => y.UpdatedAt, now)
                    .SetProperty(y => y.UpdatedByUserId, _tenant.UserId));
            return changed == 1
                ? ServiceResult.Ok()
                : ServiceResult.Fail(ServiceErrorKind.Conflict, ChangedMeanwhile);
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            var year = await _db.SchoolYears.FirstOrDefaultAsync(y => y.Id == id);
            if (year == null) return ServiceResult.NotFound();
            if (year.Status == SchoolYearStatus.Closed)
                return ServiceResult.Fail(ServiceErrorKind.Conflict, "A closed school year cannot be changed.");
            if (year.IsCurrent)
                return ServiceResult.Fail(ServiceErrorKind.Conflict, "The current school year cannot be deleted.");
            if (await _db.CalendarPeriods.AnyAsync(p => p.SchoolYearId == id)
                || await _db.SchoolYears.AnyAsync(y => y.CopiedFromSchoolYearId == id)
                || await _db.TeacherYearSettings.AnyAsync(s => s.SchoolYearId == id)
                || await _db.Shifts.AnyAsync(s => s.SchoolYearId == id))
                return ServiceResult.Fail(ServiceErrorKind.Conflict, "The school year has associated data and cannot be deleted.");

            _db.SchoolYears.Remove(year);
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // A period was added meanwhile (foreign key): the year keeps its data.
                return ServiceResult.Fail(ServiceErrorKind.Conflict, "The school year has associated data and cannot be deleted.");
            }
            return ServiceResult.Ok();
        }

        private static ServiceResult? ValidateInput(SchoolYearInput input)
        {
            if (input.StartDate == null || input.EndDate == null)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "Enter the start and end dates.", "StartDate");
            if (input.EndDate <= input.StartDate)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The end date must be after the start date.", "EndDate");
            if (input.EndDate.Value.DayNumber - input.StartDate.Value.DayNumber > 366)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "A school year cannot be longer than one year.", "EndDate");
            if (input.WorkingDays.Count == 0)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "Select at least one working day.", "WorkingDays");
            if (input.WeekMode == WeekMode.AlternatingAB)
            {
                if (input.WeekAReferenceDate == null)
                    return ServiceResult.Fail(ServiceErrorKind.Validation,
                        "Alternating weeks need the date of a Monday in a week A.", "WeekAReferenceDate");
                if (input.WeekAReferenceDate.Value.DayOfWeek != DayOfWeek.Monday)
                    return ServiceResult.Fail(ServiceErrorKind.Validation,
                        "The reference date of week A must be a Monday.", "WeekAReferenceDate");
            }
            else if (input.WeekMode != WeekMode.Single)
            {
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The operation failed.", "WeekMode");
            }
            return null;
        }

        /// <summary>Unique name and no overlapping interval inside the institution (filter limits to the active one).</summary>
        private async Task<ServiceResult?> CheckConflictsAsync(int? id, SchoolYearInput input)
        {
            if (await _db.SchoolYears.AnyAsync(y => y.Id != id && y.Name == input.Name))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "A school year with this name already exists.", "Name");
            if (await _db.SchoolYears.AnyAsync(y => y.Id != id && y.StartDate <= input.EndDate && input.StartDate <= y.EndDate))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "The interval overlaps another school year of the institution.", "StartDate");
            return null;
        }

        private static void Apply(SchoolYearInput input, SchoolYear year)
        {
            year.Name = input.Name;
            year.StartDate = input.StartDate!.Value;
            year.EndDate = input.EndDate!.Value;
            year.WorkingDaysMask = input.WorkingDaysMask();
            year.WeekMode = input.WeekMode;
            year.WeekAReferenceDate = input.WeekMode == WeekMode.AlternatingAB ? input.WeekAReferenceDate : null;
        }

        /// <summary>
        /// Serializes the changes of the institution's years (overlap checks, current year): the
        /// institution row is locked until the end of the transaction.
        /// </summary>
        private Task LockInstitutionAsync(int institutionId) =>
            _db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM [Institutions] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {institutionId}");

        private const string ChangedMeanwhile = "The school year was changed by someone else. Reload the page and try again.";

        private Task<ServiceResult> InTransactionAsync(Func<Task<ServiceResult>> work) =>
            InTransactionAsync(work, () => ServiceResult.Fail(ServiceErrorKind.Conflict, ChangedMeanwhile));

        private Task<ServiceResult<int>> InTransactionAsync(Func<Task<ServiceResult<int>>> work) =>
            InTransactionAsync(work, () => ServiceResult<int>.Fail(ServiceErrorKind.Conflict, ChangedMeanwhile));

        private async Task<T> InTransactionAsync<T>(Func<Task<T>> work, Func<T> conflict) where T : ServiceResult
        {
            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            try
            {
                var result = await work();
                if (result.Succeeded) await tx.CommitAsync();
                else await tx.RollbackAsync();
                return result;
            }
            catch (Exception ex) when (DbErrors.IsUniqueViolation(ex) || DbErrors.IsConcurrencyConflict(ex))
            {
                // A deadlock victim's transaction is already rolled back by the server.
                try { await tx.RollbackAsync(); } catch (InvalidOperationException) { }
                _db.ChangeTracker.Clear();
                return conflict();
            }
        }
    }
}
