/* =============================================================================
   ROLLBACK etapa 3.1 – ATENȚIE: ȘTERGE tabelele Shifts, ShiftBreaks, TimeSlots și ShiftGradeLevels
   cu toate datele lor (schimburile din toți anii școlari, pauzele speciale, intervalele orare standard
   și particularizate pe zile, schimbul implicit al nivelurilor de studiu).
   Anii școlari, nivelurile de studiu și celelalte date nu sunt atinse.
   Rulați doar dacă trebuie anulată instalarea și după backup.
   Precondiție: rollback-ul etapei 3.2 a fost rulat mai întâi.
   Readuce baza la migrația 20261216095006_AddTeachers.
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

IF EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups')
BEGIN
    RAISERROR(N'Rulați mai întâi rollback/08_Rollback_AddStudentClassesAndGroups.sql (migrația 20261216125956_AddStudentClassesAndGroups este încă aplicată).', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    DROP TABLE [ShiftBreaks];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    DROP TABLE [ShiftGradeLevels];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    DROP TABLE [TimeSlots];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    DROP TABLE [Shifts];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    DELETE FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots';
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
