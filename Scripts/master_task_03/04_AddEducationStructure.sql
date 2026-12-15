/* =============================================================================
   ProTIC – Orar, etapa 2.3: structura de învățământ
   Migrația EF: 20261215124942_AddEducationStructure
   Creează: EducationCycles (cicluri, cu intervalul de clase), GradeLevels (niveluri / ani de studiu),
            EducationTracks (filiere), EducationTrackCycles (filieră – ciclu), Profiles (profiluri),
            Specializations (specializări), StudyRegimes (regimuri de studiu).
   Tabelele pornesc goale (structura se configurează din aplicație, inclusiv cu „Configurare rapidă”).
   Nu modifică și nu șterge tabele sau date existente.

   Precondiție: scriptul 03_AddBuildingsAndRooms.sql a fost rulat (20261215114508_AddBuildingsAndRooms).
   Idempotent și tranzacțional, ca 01–03.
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

IF NOT EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261215114508_AddBuildingsAndRooms')
BEGIN
    RAISERROR(N'Precondiție neîndeplinită: migrația 20261215114508_AddBuildingsAndRooms nu este aplicată. Rulați mai întâi 03_AddBuildingsAndRooms.sql.', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE TABLE [EducationCycles] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [GradeFrom] tinyint NOT NULL,
        [GradeTo] tinyint NOT NULL,
        [Color] char(7) NOT NULL,
        [InstitutionId] int NOT NULL,
        [DisplayOrder] int NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_EducationCycles] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_EducationCycles_Id_InstitutionId] UNIQUE ([Id], [InstitutionId]),
        CONSTRAINT [CK_EducationCycles_Color] CHECK ([Color] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'),
        CONSTRAINT [CK_EducationCycles_DisplayOrder] CHECK ([DisplayOrder] BETWEEN 0 AND 9999),
        CONSTRAINT [CK_EducationCycles_Grades] CHECK ([GradeFrom] >= 0 AND [GradeTo] <= 14 AND [GradeFrom] <= [GradeTo]),
        CONSTRAINT [FK_EducationCycles_Institutions_InstitutionId] FOREIGN KEY ([InstitutionId]) REFERENCES [Institutions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE TABLE [EducationTracks] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Description] nvarchar(500) NULL,
        [InstitutionId] int NOT NULL,
        [DisplayOrder] int NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_EducationTracks] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_EducationTracks_Id_InstitutionId] UNIQUE ([Id], [InstitutionId]),
        CONSTRAINT [CK_EducationTracks_DisplayOrder] CHECK ([DisplayOrder] BETWEEN 0 AND 9999),
        CONSTRAINT [FK_EducationTracks_Institutions_InstitutionId] FOREIGN KEY ([InstitutionId]) REFERENCES [Institutions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE TABLE [StudyRegimes] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Description] nvarchar(500) NULL,
        [InstitutionId] int NOT NULL,
        [DisplayOrder] int NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_StudyRegimes] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_StudyRegimes_Id_InstitutionId] UNIQUE ([Id], [InstitutionId]),
        CONSTRAINT [CK_StudyRegimes_DisplayOrder] CHECK ([DisplayOrder] BETWEEN 0 AND 9999),
        CONSTRAINT [FK_StudyRegimes_Institutions_InstitutionId] FOREIGN KEY ([InstitutionId]) REFERENCES [Institutions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE TABLE [GradeLevels] (
        [Id] int NOT NULL IDENTITY,
        [EducationCycleId] int NOT NULL,
        [GradeNumber] tinyint NOT NULL,
        [DisplayName] nvarchar(50) NOT NULL,
        [ShortName] nvarchar(10) NOT NULL,
        [InstitutionId] int NOT NULL,
        [DisplayOrder] int NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_GradeLevels] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_GradeLevels_Id_InstitutionId] UNIQUE ([Id], [InstitutionId]),
        CONSTRAINT [CK_GradeLevels_DisplayOrder] CHECK ([DisplayOrder] BETWEEN 0 AND 9999),
        CONSTRAINT [CK_GradeLevels_GradeNumber] CHECK ([GradeNumber] BETWEEN 0 AND 14),
        CONSTRAINT [FK_GradeLevels_EducationCycles_EducationCycleId_InstitutionId] FOREIGN KEY ([EducationCycleId], [InstitutionId]) REFERENCES [EducationCycles] ([Id], [InstitutionId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE TABLE [EducationTrackCycles] (
        [EducationTrackId] int NOT NULL,
        [EducationCycleId] int NOT NULL,
        [InstitutionId] int NOT NULL,
        CONSTRAINT [PK_EducationTrackCycles] PRIMARY KEY ([EducationTrackId], [EducationCycleId]),
        CONSTRAINT [FK_EducationTrackCycles_EducationCycles_EducationCycleId_InstitutionId] FOREIGN KEY ([EducationCycleId], [InstitutionId]) REFERENCES [EducationCycles] ([Id], [InstitutionId]) ON DELETE CASCADE,
        CONSTRAINT [FK_EducationTrackCycles_EducationTracks_EducationTrackId_InstitutionId] FOREIGN KEY ([EducationTrackId], [InstitutionId]) REFERENCES [EducationTracks] ([Id], [InstitutionId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE TABLE [Profiles] (
        [Id] int NOT NULL IDENTITY,
        [EducationTrackId] int NOT NULL,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Description] nvarchar(500) NULL,
        [InstitutionId] int NOT NULL,
        [DisplayOrder] int NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Profiles] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_Profiles_Id_InstitutionId] UNIQUE ([Id], [InstitutionId]),
        CONSTRAINT [CK_Profiles_DisplayOrder] CHECK ([DisplayOrder] BETWEEN 0 AND 9999),
        CONSTRAINT [FK_Profiles_EducationTracks_EducationTrackId_InstitutionId] FOREIGN KEY ([EducationTrackId], [InstitutionId]) REFERENCES [EducationTracks] ([Id], [InstitutionId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE TABLE [Specializations] (
        [Id] int NOT NULL IDENTITY,
        [ProfileId] int NOT NULL,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [ShortName] nvarchar(20) NULL,
        [Description] nvarchar(500) NULL,
        [InstitutionId] int NOT NULL,
        [DisplayOrder] int NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Specializations] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_Specializations_Id_InstitutionId] UNIQUE ([Id], [InstitutionId]),
        CONSTRAINT [CK_Specializations_DisplayOrder] CHECK ([DisplayOrder] BETWEEN 0 AND 9999),
        CONSTRAINT [FK_Specializations_Profiles_ProfileId_InstitutionId] FOREIGN KEY ([ProfileId], [InstitutionId]) REFERENCES [Profiles] ([Id], [InstitutionId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE UNIQUE INDEX [IX_EducationCycles_InstitutionId_Code] ON [EducationCycles] ([InstitutionId], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE UNIQUE INDEX [IX_EducationCycles_InstitutionId_Name] ON [EducationCycles] ([InstitutionId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE INDEX [IX_EducationTrackCycles_EducationCycleId_InstitutionId] ON [EducationTrackCycles] ([EducationCycleId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE INDEX [IX_EducationTrackCycles_EducationTrackId_InstitutionId] ON [EducationTrackCycles] ([EducationTrackId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE UNIQUE INDEX [IX_EducationTracks_InstitutionId_Code] ON [EducationTracks] ([InstitutionId], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE UNIQUE INDEX [IX_EducationTracks_InstitutionId_Name] ON [EducationTracks] ([InstitutionId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE UNIQUE INDEX [IX_GradeLevels_EducationCycleId_GradeNumber] ON [GradeLevels] ([EducationCycleId], [GradeNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE INDEX [IX_GradeLevels_EducationCycleId_InstitutionId] ON [GradeLevels] ([EducationCycleId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE INDEX [IX_Profiles_EducationTrackId_InstitutionId] ON [Profiles] ([EducationTrackId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Profiles_EducationTrackId_Name] ON [Profiles] ([EducationTrackId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Profiles_InstitutionId_Code] ON [Profiles] ([InstitutionId], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Specializations_InstitutionId_Code] ON [Specializations] ([InstitutionId], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE INDEX [IX_Specializations_ProfileId_InstitutionId] ON [Specializations] ([ProfileId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Specializations_ProfileId_Name] ON [Specializations] ([ProfileId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StudyRegimes_InstitutionId_Code] ON [StudyRegimes] ([InstitutionId], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StudyRegimes_InstitutionId_Name] ON [StudyRegimes] ([InstitutionId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215124942_AddEducationStructure'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215124942_AddEducationStructure', N'10.0.5');
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
