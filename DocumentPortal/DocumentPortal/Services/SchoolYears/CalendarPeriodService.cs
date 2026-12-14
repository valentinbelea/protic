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
    public interface ICalendarPeriodService
    {
        Task<ServiceResult<CalendarPeriod>> GetAsync(int id);
        Task<ServiceResult<int>> CreateAsync(int schoolYearId, CalendarPeriodInput input);
        Task<ServiceResult> UpdateAsync(int id, CalendarPeriodInput input, byte[]? rowVersion);
        Task<ServiceResult> DeleteAsync(int id);
    }

    public class CalendarPeriodService : ICalendarPeriodService
    {
        private const string ChangedMeanwhile = "The period was changed by someone else. Reload the page and try again.";

        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public CalendarPeriodService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        private SchoolYearPermissions Permissions => SchoolYearPermissions.For(_tenant);

        public async Task<ServiceResult<CalendarPeriod>> GetAsync(int id)
        {
            if (!Permissions.CanView) return ServiceResult<CalendarPeriod>.Forbidden();
            var period = await _db.CalendarPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
            return period == null ? ServiceResult<CalendarPeriod>.NotFound() : ServiceResult<CalendarPeriod>.Ok(period);
        }

        public async Task<ServiceResult<int>> CreateAsync(int schoolYearId, CalendarPeriodInput input)
        {
            if (!Permissions.CanManage) return ServiceResult<int>.Forbidden();
            input.Normalize();

            return await InTransactionAsync(async () =>
            {
                var year = await LockYearAsync(schoolYearId);
                if (year == null) return ServiceResult<int>.NotFound();
                var invalid = await ValidateAsync(year, null, input);
                if (invalid != null) return ServiceResult<int>.From(invalid);

                var period = new CalendarPeriod
                {
                    SchoolYearId = year.Id,
                    InstitutionId = year.InstitutionId,
                    CreatedAt = DateTime.UtcNow,
                    CreatedByUserId = _tenant.UserId
                };
                Apply(input, period);
                _db.CalendarPeriods.Add(period);
                await _db.SaveChangesAsync();
                return ServiceResult<int>.Ok(period.Id);
            }, () => ServiceResult<int>.Fail(ServiceErrorKind.Conflict, ChangedMeanwhile));
        }

        public async Task<ServiceResult> UpdateAsync(int id, CalendarPeriodInput input, byte[]? rowVersion)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();
            input.Normalize();

            return await InTransactionAsync(async () =>
            {
                var yearId = await _db.CalendarPeriods.Where(p => p.Id == id).Select(p => (int?)p.SchoolYearId).FirstOrDefaultAsync();
                if (yearId == null) return ServiceResult.NotFound();
                var year = await LockYearAsync(yearId.Value);
                if (year == null) return ServiceResult.NotFound();

                var period = await _db.CalendarPeriods.FirstOrDefaultAsync(p => p.Id == id);
                if (period == null) return ServiceResult.NotFound();
                if (rowVersion != null && !rowVersion.SequenceEqual(period.RowVersion))
                    return ServiceResult.Fail(ServiceErrorKind.Conflict, ChangedMeanwhile);

                var invalid = await ValidateAsync(year, id, input);
                if (invalid != null) return invalid;

                Apply(input, period);
                period.UpdatedAt = DateTime.UtcNow;
                period.UpdatedByUserId = _tenant.UserId;
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, () => ServiceResult.Fail(ServiceErrorKind.Conflict, ChangedMeanwhile));
        }

        public async Task<ServiceResult> DeleteAsync(int id)
        {
            if (!Permissions.CanManage) return ServiceResult.Forbidden();

            return await InTransactionAsync(async () =>
            {
                var period = await _db.CalendarPeriods.FirstOrDefaultAsync(p => p.Id == id);
                if (period == null) return ServiceResult.NotFound();
                var year = await LockYearAsync(period.SchoolYearId);
                if (year == null) return ServiceResult.NotFound();
                if (year.Status == SchoolYearStatus.Closed)
                    return ServiceResult.Fail(ServiceErrorKind.Conflict, "A closed school year cannot be changed.");

                _db.CalendarPeriods.Remove(period);
                await _db.SaveChangesAsync();
                return ServiceResult.Ok();
            }, () => ServiceResult.Fail(ServiceErrorKind.Conflict, ChangedMeanwhile));
        }

        private async Task<ServiceResult?> ValidateAsync(SchoolYear year, int? periodId, CalendarPeriodInput input)
        {
            if (year.Status == SchoolYearStatus.Closed)
                return ServiceResult.Fail(ServiceErrorKind.Conflict, "A closed school year cannot be changed.");
            if (input.Type == null || !Enum.IsDefined(input.Type.Value))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "Choose the period type.", "Type");
            if (string.IsNullOrEmpty(input.Name))
                return ServiceResult.Fail(ServiceErrorKind.Validation, "Enter the name of the period.", "Name");
            if (input.StartDate == null || input.EndDate == null)
                return ServiceResult.Fail(ServiceErrorKind.Validation, "Enter the start and end dates.", "StartDate");

            var others = await _db.CalendarPeriods.AsNoTracking()
                .Where(p => p.SchoolYearId == year.Id && p.Id != periodId)
                .Select(p => new CalendarPeriodInfo(p.Id, p.Type, p.Name, p.StartDate, p.EndDate, p.HasRegularClasses, p.ActsAsDayOfWeek))
                .ToListAsync();

            var candidate = new CalendarPeriodInfo(periodId ?? 0, input.Type.Value, input.Name, input.StartDate.Value,
                input.EndDate.Value, input.HasRegularClasses, (byte?)input.ActsAsDayOfWeek);
            var error = SchoolCalendar.ValidatePeriod(SchoolCalendarService.RulesOf(year), candidate, others);
            return error == null ? null : ServiceResult.Fail(ServiceErrorKind.Validation, error.Value.MessageKey, error.Value.Field);
        }

        private static void Apply(CalendarPeriodInput input, CalendarPeriod period)
        {
            period.Type = input.Type!.Value;
            period.Name = input.Name;
            period.StartDate = input.StartDate!.Value;
            period.EndDate = input.EndDate!.Value;
            period.HasRegularClasses = input.HasRegularClasses;
            period.ActsAsDayOfWeek = (byte?)input.ActsAsDayOfWeek;
            period.Notes = input.Notes;
        }

        /// <summary>
        /// Loads the year (institution filter applies) and locks it until the end of the transaction, so the
        /// overlap checks of concurrent period changes and year changes run one after another.
        /// </summary>
        private Task<SchoolYear?> LockYearAsync(int schoolYearId) =>
            _db.SchoolYears
                .FromSqlInterpolated($"SELECT * FROM [SchoolYears] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {schoolYearId}")
                .AsNoTracking()
                .FirstOrDefaultAsync();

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
            catch (Exception ex) when (DbErrors.IsConcurrencyConflict(ex))
            {
                // A deadlock victim's transaction is already rolled back by the server.
                try { await tx.RollbackAsync(); } catch (InvalidOperationException) { }
                _db.ChangeTracker.Clear();
                return conflict();
            }
        }
    }
}
