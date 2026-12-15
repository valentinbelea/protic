/* =============================================================================
   ProTIC – Orar, etapa 2.2: clădiri, săli și nomenclatoare
   Migrația EF: 20261215114508_AddBuildingsAndRooms
   Creează: Buildings, BuildingDistances (timpi de deplasare), RoomTypes (+ 10 tipuri de sistem:
            GENERAL, INFO, CHIM, FIZ, BIO, SPORT, TEREN, MULTI, ATELIER, AMF), Rooms.
   Nu modifică și nu șterge tabele sau date existente.

   Precondiție: scriptul 02_AddSchoolYearsAndCalendar.sql a fost rulat (20261214165333_AddSchoolYearsAndCalendar).
   Idempotent și tranzacțional, ca 01 și 02.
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

IF NOT EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261214165333_AddSchoolYearsAndCalendar')
BEGIN
    RAISERROR(N'Precondiție neîndeplinită: migrația 20261214165333_AddSchoolYearsAndCalendar nu este aplicată. Rulați mai întâi 02_AddSchoolYearsAndCalendar.sql.', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    CREATE TABLE [Buildings] (
        [Id] int NOT NULL IDENTITY,
        [InstitutionId] int NOT NULL,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Address] nvarchar(250) NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [Notes] nvarchar(500) NULL,
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Buildings] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_Buildings_Id_InstitutionId] UNIQUE ([Id], [InstitutionId]),
        CONSTRAINT [FK_Buildings_Institutions_InstitutionId] FOREIGN KEY ([InstitutionId]) REFERENCES [Institutions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    CREATE TABLE [RoomTypes] (
        [Id] int NOT NULL IDENTITY,
        [InstitutionId] int NULL,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Description] nvarchar(300) NULL,
        [Color] char(7) NOT NULL,
        [IsSystem] bit NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_RoomTypes] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_RoomTypes_Color] CHECK ([Color] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'),
        CONSTRAINT [CK_RoomTypes_Scope] CHECK (([IsSystem] = 1 AND [InstitutionId] IS NULL) OR ([IsSystem] = 0 AND [InstitutionId] IS NOT NULL)),
        CONSTRAINT [FK_RoomTypes_Institutions_InstitutionId] FOREIGN KEY ([InstitutionId]) REFERENCES [Institutions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    CREATE TABLE [BuildingDistances] (
        [BuildingAId] int NOT NULL,
        [BuildingBId] int NOT NULL,
        [InstitutionId] int NOT NULL,
        [TravelMinutes] smallint NOT NULL,
        [UpdatedAt] datetime2(0) NOT NULL,
        [UpdatedByUserId] int NULL,
        CONSTRAINT [PK_BuildingDistances] PRIMARY KEY ([BuildingAId], [BuildingBId]),
        CONSTRAINT [CK_BuildingDistances_Minutes] CHECK ([TravelMinutes] BETWEEN 0 AND 240),
        CONSTRAINT [CK_BuildingDistances_Order] CHECK ([BuildingAId] < [BuildingBId]),
        CONSTRAINT [FK_BuildingDistances_Buildings_BuildingAId_InstitutionId] FOREIGN KEY ([BuildingAId], [InstitutionId]) REFERENCES [Buildings] ([Id], [InstitutionId]) ON DELETE CASCADE,
        CONSTRAINT [FK_BuildingDistances_Buildings_BuildingBId_InstitutionId] FOREIGN KEY ([BuildingBId], [InstitutionId]) REFERENCES [Buildings] ([Id], [InstitutionId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    CREATE TABLE [Rooms] (
        [Id] int NOT NULL IDENTITY,
        [InstitutionId] int NOT NULL,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [RoomTypeId] int NOT NULL,
        [Capacity] smallint NOT NULL,
        [EquippedSeats] smallint NULL,
        [BuildingId] int NULL,
        [Floor] smallint NULL,
        [MaxConcurrentActivities] tinyint NOT NULL DEFAULT CAST(1 AS tinyint),
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [Notes] nvarchar(500) NULL,
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Rooms] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Rooms_Capacity] CHECK ([Capacity] BETWEEN 1 AND 2000),
        CONSTRAINT [CK_Rooms_EquippedSeats] CHECK ([EquippedSeats] IS NULL OR ([EquippedSeats] >= 0 AND [EquippedSeats] <= [Capacity])),
        CONSTRAINT [CK_Rooms_Floor] CHECK ([Floor] IS NULL OR [Floor] BETWEEN -10 AND 200),
        CONSTRAINT [CK_Rooms_MaxConcurrent] CHECK ([MaxConcurrentActivities] BETWEEN 1 AND 50),
        CONSTRAINT [FK_Rooms_Buildings_BuildingId_InstitutionId] FOREIGN KEY ([BuildingId], [InstitutionId]) REFERENCES [Buildings] ([Id], [InstitutionId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Rooms_Institutions_InstitutionId] FOREIGN KEY ([InstitutionId]) REFERENCES [Institutions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Rooms_RoomTypes_RoomTypeId] FOREIGN KEY ([RoomTypeId]) REFERENCES [RoomTypes] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Color', N'CreatedAt', N'CreatedByUserId', N'Description', N'InstitutionId', N'IsActive', N'IsSystem', N'Name', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[RoomTypes]'))
        SET IDENTITY_INSERT [RoomTypes] ON;
    EXEC(N'INSERT INTO [RoomTypes] ([Id], [Code], [Color], [CreatedAt], [CreatedByUserId], [Description], [InstitutionId], [IsActive], [IsSystem], [Name], [UpdatedAt], [UpdatedByUserId])
    VALUES (1, N''GENERAL'', ''#DCE8FB'', ''2026-12-15T00:00:00Z'', NULL, NULL, NULL, CAST(1 AS bit), CAST(1 AS bit), N''Sală de clasă'', NULL, NULL),
    (2, N''INFO'', ''#D6F0EE'', ''2026-12-15T00:00:00Z'', NULL, NULL, NULL, CAST(1 AS bit), CAST(1 AS bit), N''Laborator informatică'', NULL, NULL),
    (3, N''CHIM'', ''#F6DCEB'', ''2026-12-15T00:00:00Z'', NULL, NULL, NULL, CAST(1 AS bit), CAST(1 AS bit), N''Laborator chimie'', NULL, NULL),
    (4, N''FIZ'', ''#E4DDF7'', ''2026-12-15T00:00:00Z'', NULL, NULL, NULL, CAST(1 AS bit), CAST(1 AS bit), N''Laborator fizică'', NULL, NULL),
    (5, N''BIO'', ''#DDF1D9'', ''2026-12-15T00:00:00Z'', NULL, NULL, NULL, CAST(1 AS bit), CAST(1 AS bit), N''Laborator biologie'', NULL, NULL),
    (6, N''SPORT'', ''#FFE2C7'', ''2026-12-15T00:00:00Z'', NULL, NULL, NULL, CAST(1 AS bit), CAST(1 AS bit), N''Sală de sport'', NULL, NULL),
    (7, N''TEREN'', ''#E8F3C9'', ''2026-12-15T00:00:00Z'', NULL, NULL, NULL, CAST(1 AS bit), CAST(1 AS bit), N''Teren de sport'', NULL, NULL),
    (8, N''MULTI'', ''#FFF1B8'', ''2026-12-15T00:00:00Z'', NULL, NULL, NULL, CAST(1 AS bit), CAST(1 AS bit), N''Sală multifuncțională'', NULL, NULL),
    (9, N''ATELIER'', ''#EBDCCB'', ''2026-12-15T00:00:00Z'', NULL, NULL, NULL, CAST(1 AS bit), CAST(1 AS bit), N''Atelier'', NULL, NULL),
    (10, N''AMF'', ''#F8D7D3'', ''2026-12-15T00:00:00Z'', NULL, NULL, NULL, CAST(1 AS bit), CAST(1 AS bit), N''Amfiteatru'', NULL, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Color', N'CreatedAt', N'CreatedByUserId', N'Description', N'InstitutionId', N'IsActive', N'IsSystem', N'Name', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[RoomTypes]'))
        SET IDENTITY_INSERT [RoomTypes] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    CREATE INDEX [IX_BuildingDistances_BuildingAId_InstitutionId] ON [BuildingDistances] ([BuildingAId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    CREATE INDEX [IX_BuildingDistances_BuildingBId_InstitutionId] ON [BuildingDistances] ([BuildingBId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    CREATE INDEX [IX_BuildingDistances_InstitutionId] ON [BuildingDistances] ([InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Buildings_InstitutionId_Code] ON [Buildings] ([InstitutionId], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Buildings_InstitutionId_Name] ON [Buildings] ([InstitutionId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    CREATE INDEX [IX_Rooms_BuildingId_InstitutionId] ON [Rooms] ([BuildingId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Rooms_InstitutionId_Code] ON [Rooms] ([InstitutionId], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    CREATE INDEX [IX_Rooms_RoomTypeId] ON [Rooms] ([RoomTypeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_RoomTypes_InstitutionId_Code] ON [RoomTypes] ([InstitutionId], [Code]) WHERE [InstitutionId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_RoomTypes_SystemCode] ON [RoomTypes] ([Code]) WHERE [InstitutionId] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215114508_AddBuildingsAndRooms', N'10.0.5');
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
