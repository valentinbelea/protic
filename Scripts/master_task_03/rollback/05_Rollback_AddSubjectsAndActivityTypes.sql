/* =============================================================================
   ROLLBACK etapa 2.4 – ATENȚIE: ȘTERGE tabelele Subjects, ActivityTypes, SubjectActivityTypes și
   SubjectRoomRequirements cu toate datele lor (discipline, tipuri de activități proprii și de sistem,
   activitățile disciplinelor, compatibilitățile cu sălile).
   Rulați doar dacă trebuie anulată instalarea și după backup.
   Precondiție: rollback-ul etapei 2.5 a fost rulat mai întâi.
   Readuce baza la migrația 20261215124942_AddEducationStructure.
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

IF EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261216095006_AddTeachers')
BEGIN
    RAISERROR(N'Rulați mai întâi rollback/06_Rollback_AddTeachers.sql (migrația 20261216095006_AddTeachers este încă aplicată).', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    DROP TABLE [SubjectRoomRequirements];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    DROP TABLE [SubjectActivityTypes];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    DROP TABLE [ActivityTypes];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    DROP TABLE [Subjects];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    DELETE FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes';
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
