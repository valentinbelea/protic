/* =============================================================================
   ROLLBACK etapa 2.3 – ATENȚIE: ȘTERGE tabelele EducationCycles, GradeLevels, EducationTracks,
   EducationTrackCycles, Profiles, Specializations și StudyRegimes cu toate datele lor
   (cicluri, niveluri, filiere, profiluri, specializări, regimuri de studiu).
   Rulați doar dacă trebuie anulată instalarea și după backup.
   Precondiție: rollback-ul etapei 2.4 a fost rulat mai întâi.
   Readuce baza la migrația 20261215114508_AddBuildingsAndRooms.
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

IF EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes')
BEGIN
    RAISERROR(N'Rulați mai întâi rollback/05_Rollback_AddSubjectsAndActivityTypes.sql (migrația 20261215143914_AddSubjectsAndActivityTypes este încă aplicată).', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    DROP TABLE [EducationTrackCycles];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    DROP TABLE [GradeLevels];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    DROP TABLE [Specializations];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    DROP TABLE [StudyRegimes];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    DROP TABLE [EducationCycles];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    DROP TABLE [Profiles];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    DROP TABLE [EducationTracks];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    DELETE FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure';
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
