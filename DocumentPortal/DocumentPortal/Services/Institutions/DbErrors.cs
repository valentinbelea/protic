using System;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Institutions
{
    internal static class DbErrors
    {
        /// <summary>Unique index or primary key violation (SQL Server 2601 / 2627).</summary>
        public static bool IsUniqueViolation(Exception ex) => HasSqlError(ex, 2601, 2627);

        /// <summary>
        /// Optimistic concurrency failure, or deadlock victim (SQL Server 1205). EF's execution strategy
        /// wraps transient errors such as deadlocks in an InvalidOperationException, so the whole chain
        /// of inner exceptions is inspected.
        /// </summary>
        public static bool IsConcurrencyConflict(Exception ex)
        {
            for (var e = ex; e != null; e = e.InnerException)
            {
                if (e is DbUpdateConcurrencyException) return true;
            }
            return HasSqlError(ex, 1205);
        }

        private static bool HasSqlError(Exception ex, params int[] numbers)
        {
            for (var e = ex; e != null; e = e.InnerException)
            {
                if (e is SqlException sql && Array.IndexOf(numbers, sql.Number) >= 0) return true;
            }
            return false;
        }
    }
}
