/* =============================================================================
   ROLLBACK etapa 1 – ATENȚIE: ȘTERGE instituțiile, solicitările, apartenențele
   și rolurile pe instituție, cu toate datele lor. Rulați doar după backup.
   Precondiție: rollback-ul etapei 2.1 a fost rulat mai întâi.
   Readuce baza la migrația 20260326075724_AddQuizSubmissions.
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

IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NULL
BEGIN
    RAISERROR(N'Precondiție neîndeplinită: tabela __EFMigrationsHistory nu există. Rulați mai întâi 00_BaselineMigrationsHistory.sql.', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

IF EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261214165333_AddSchoolYearsAndCalendar')
BEGIN
    RAISERROR(N'Rulați mai întâi rollback/02_Rollback_AddSchoolYearsAndCalendar.sql (migrația 20261214165333_AddSchoolYearsAndCalendar este încă aplicată).', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    DROP TABLE [InstitutionRequests];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    DROP TABLE [UserInstitutionRoles];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    DROP TABLE [InstitutionRoles];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    DROP TABLE [UserInstitutions];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    DROP TABLE [Institutions];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    DELETE FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions';
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
