/* =============================================================================
   ROLLBACK etapa 2.5 – ATENȚIE: ȘTERGE tabelele Teachers, TeacherInstitutions, TeacherSubjects și
   TeacherYearSettings cu toate datele lor (profesori, legăturile cu conturile de utilizator, codurile și
   culorile din instituții, disciplinele predate, normele și limitele din toți anii școlari).
   Conturile de utilizator nu sunt atinse.
   Rulați doar dacă trebuie anulată instalarea și după backup.
   Precondiție: rollback-ul etapei 3.1 a fost rulat mai întâi.
   Readuce baza la migrația 20261215143914_AddSubjectsAndActivityTypes.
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

IF EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots')
BEGIN
    RAISERROR(N'Rulați mai întâi rollback/07_Rollback_AddShiftsAndTimeSlots.sql (migrația 20261216111405_AddShiftsAndTimeSlots este încă aplicată).', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    DROP TABLE [TeacherSubjects];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    DROP TABLE [TeacherYearSettings];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    DROP TABLE [TeacherInstitutions];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    DROP TABLE [Teachers];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    DELETE FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers';
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
