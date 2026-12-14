using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DocumentPortal.Services.Institutions
{
    internal static class DbErrors
    {
        /// <summary>Unique index or primary key violation (SQL Server 2601 / 2627).</summary>
        public static bool IsUniqueViolation(DbUpdateException ex) =>
            ex.InnerException is SqlException { Number: 2601 or 2627 };

        /// <summary>Deadlock victim or serialization conflict (SQL Server 1205).</summary>
        public static bool IsConcurrencyConflict(System.Exception ex) =>
            ex is DbUpdateConcurrencyException
            || ex.InnerException is SqlException { Number: 1205 }
            || ex is SqlException { Number: 1205 };
    }
}
