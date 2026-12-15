/* =============================================================================
   ROLLBACK etapa 2.2 – ATENȚIE: ȘTERGE tabelele Buildings, BuildingDistances, RoomTypes și Rooms
   cu toate datele lor (clădiri, timpi de deplasare, tipuri de săli proprii și de sistem, săli).
   Rulați doar dacă trebuie anulată instalarea și după backup.
   Readuce baza la migrația 20261214165333_AddSchoolYearsAndCalendar.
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
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    DROP TABLE [BuildingDistances];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    DROP TABLE [Rooms];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    DROP TABLE [Buildings];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    DROP TABLE [RoomTypes];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    DELETE FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms';
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
