/* =============================================================================
   ROLLBACK etapa 2.1 – ATENȚIE: ȘTERGE tabelele SchoolYears și CalendarPeriods
   cu toate datele lor. Rulați doar dacă trebuie anulată instalarea și după backup.
   Readuce baza la migrația 20261214162402_AddInstitutions.
   ============================================================================= */
SET NOCOUNT ON;
SET XACT_ABORT ON;             -- la orice eroare se anulează toată tranzacția
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;      -- necesar indecșilor filtrați (și la rularea cu sqlcmd)
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
GO


BEGIN TRANSACTION;
IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214165333_AddSchoolYearsAndCalendar'
)
BEGIN
    DROP TABLE [CalendarPeriods];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214165333_AddSchoolYearsAndCalendar'
)
BEGIN
    DROP TABLE [SchoolYears];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214165333_AddSchoolYearsAndCalendar'
)
BEGIN
    DELETE FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214165333_AddSchoolYearsAndCalendar';
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
