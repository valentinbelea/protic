using System;
using System.Data;
using System.Threading.Tasks;
using DocumentPortal.Data;
using DocumentPortal.Services.Institutions;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services
{
    /// <summary>
    /// Write transactions of the institution nomenclatures (infrastructure, education structure). The institution
    /// row is locked (UPDLOCK, HOLDLOCK) so that uniqueness checks, bulk generation and deactivation rules run one
    /// after another inside an institution; unique indexes and constraints remain the final guard.
    /// </summary>
    internal static class InstitutionTx
    {
        public const string ChangedMeanwhile = "The data was changed by someone else. Reload the page and try again.";

        public static ServiceResult Conflict() => ServiceResult.Fail(ServiceErrorKind.Conflict, ChangedMeanwhile);
        public static ServiceResult<T> Conflict<T>() => ServiceResult<T>.Fail(ServiceErrorKind.Conflict, ChangedMeanwhile);

        public static async Task<T> RunAsync<T>(ApplicationDbContext db, int institutionId, Func<Task<T>> work, Func<T> conflict)
            where T : ServiceResult
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            try
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT 1 FROM [Institutions] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {institutionId}");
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
}
