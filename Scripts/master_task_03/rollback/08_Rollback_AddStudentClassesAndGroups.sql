/* =============================================================================
   ROLLBACK etapa 3.2 – ATENȚIE: ȘTERGE tabelele StudentClasses, StudentGroupSets, StudentGroups și
   StudentGroupSetSubjects cu toate datele lor (clasele din toți anii școlari, cu numerele de elevi,
   sălile de bază, diriginții și legăturile cu anul anterior; seturile de grupe, grupele și disciplinele
   asociate). Elimină și constrângerea unică AK_Rooms_Id_InstitutionId din Rooms (sălile nu se șterg).
   Schimburile, sălile, profesorii și celelalte date nu sunt atinse.
   Rulați doar dacă trebuie anulată instalarea și după backup.
   Precondiție: rollback-ul etapei 4.1.1 a fost rulat mai întâi.
   Readuce baza la migrația 20261216111405_AddShiftsAndTimeSlots.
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

IF EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates')
BEGIN
    RAISERROR(N'Rulați mai întâi rollback/09_Rollback_AddCurriculumTemplates.sql (migrația 20261216145726_AddCurriculumTemplates este încă aplicată).', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    DROP TABLE [StudentGroups];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    DROP TABLE [StudentGroupSetSubjects];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    DROP TABLE [StudentGroupSets];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    DROP TABLE [StudentClasses];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    ALTER TABLE [Rooms] DROP CONSTRAINT [AK_Rooms_Id_InstitutionId];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    DELETE FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups';
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
