/* =============================================================================
   ProTIC – Orar, etapa 2.4: discipline, tipuri de activități și compatibilitatea cu sălile
   Migrația EF: 20261215143914_AddSubjectsAndActivityTypes
   Creează: Subjects (discipline), ActivityTypes (tipuri de activități; + 6 tipuri de sistem:
            THEORY Teorie, LAB Laborator, PRACTICE Practică, SEMINAR Seminar, WORKSHOP Atelier, PROJECT Proiect),
            SubjectActivityTypes (disciplină – tip de activitate),
            SubjectRoomRequirements (compatibilitatea disciplinelor / activităților cu tipurile de săli).
   Disciplinele pornesc goale (se adaugă din aplicație, inclusiv cu „Preia discipline predefinite”).
   Nu modifică și nu șterge tabele sau date existente.

   Precondiție: scriptul 04_AddEducationStructure.sql a fost rulat (20261215124942_AddEducationStructure).
   Idempotent și tranzacțional, ca 01–04.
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

IF NOT EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261215124942_AddEducationStructure')
BEGIN
    RAISERROR(N'Precondiție neîndeplinită: migrația 20261215124942_AddEducationStructure nu este aplicată. Rulați mai întâi 04_AddEducationStructure.sql.', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    CREATE TABLE [ActivityTypes] (
        [Id] int NOT NULL IDENTITY,
        [InstitutionId] int NULL,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Abbreviation] nvarchar(10) NOT NULL,
        [Description] nvarchar(500) NULL,
        [IsSystem] bit NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [DisplayOrder] int NOT NULL,
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ActivityTypes] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ActivityTypes_DisplayOrder] CHECK ([DisplayOrder] BETWEEN 0 AND 9999),
        CONSTRAINT [CK_ActivityTypes_Scope] CHECK (([IsSystem] = 1 AND [InstitutionId] IS NULL) OR ([IsSystem] = 0 AND [InstitutionId] IS NOT NULL)),
        CONSTRAINT [FK_ActivityTypes_Institutions_InstitutionId] FOREIGN KEY ([InstitutionId]) REFERENCES [Institutions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    CREATE TABLE [Subjects] (
        [Id] int NOT NULL IDENTITY,
        [InstitutionId] int NOT NULL,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Abbreviation] nvarchar(10) NOT NULL,
        [Description] nvarchar(500) NULL,
        [DifficultyLevel] tinyint NOT NULL,
        [Color] char(7) NOT NULL,
        [DisplayOrder] int NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Subjects] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_Subjects_Id_InstitutionId] UNIQUE ([Id], [InstitutionId]),
        CONSTRAINT [CK_Subjects_Color] CHECK ([Color] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'),
        CONSTRAINT [CK_Subjects_Difficulty] CHECK ([DifficultyLevel] BETWEEN 1 AND 3),
        CONSTRAINT [CK_Subjects_DisplayOrder] CHECK ([DisplayOrder] BETWEEN 0 AND 9999),
        CONSTRAINT [FK_Subjects_Institutions_InstitutionId] FOREIGN KEY ([InstitutionId]) REFERENCES [Institutions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    CREATE TABLE [SubjectActivityTypes] (
        [SubjectId] int NOT NULL,
        [ActivityTypeId] int NOT NULL,
        [InstitutionId] int NOT NULL,
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        CONSTRAINT [PK_SubjectActivityTypes] PRIMARY KEY ([SubjectId], [ActivityTypeId]),
        CONSTRAINT [FK_SubjectActivityTypes_ActivityTypes_ActivityTypeId] FOREIGN KEY ([ActivityTypeId]) REFERENCES [ActivityTypes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SubjectActivityTypes_Subjects_SubjectId_InstitutionId] FOREIGN KEY ([SubjectId], [InstitutionId]) REFERENCES [Subjects] ([Id], [InstitutionId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    CREATE TABLE [SubjectRoomRequirements] (
        [Id] int NOT NULL IDENTITY,
        [InstitutionId] int NOT NULL,
        [SubjectId] int NOT NULL,
        [ActivityTypeId] int NULL,
        [RoomTypeId] int NOT NULL,
        [Level] tinyint NOT NULL,
        [RequiresEquippedSeat] bit NOT NULL,
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        CONSTRAINT [PK_SubjectRoomRequirements] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_SubjectRoomRequirements_Level] CHECK ([Level] BETWEEN 1 AND 3),
        CONSTRAINT [FK_SubjectRoomRequirements_RoomTypes_RoomTypeId] FOREIGN KEY ([RoomTypeId]) REFERENCES [RoomTypes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SubjectRoomRequirements_SubjectActivityTypes_SubjectId_ActivityTypeId] FOREIGN KEY ([SubjectId], [ActivityTypeId]) REFERENCES [SubjectActivityTypes] ([SubjectId], [ActivityTypeId]),
        CONSTRAINT [FK_SubjectRoomRequirements_Subjects_SubjectId_InstitutionId] FOREIGN KEY ([SubjectId], [InstitutionId]) REFERENCES [Subjects] ([Id], [InstitutionId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Abbreviation', N'Code', N'CreatedAt', N'CreatedByUserId', N'Description', N'DisplayOrder', N'InstitutionId', N'IsActive', N'IsSystem', N'Name', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[ActivityTypes]'))
        SET IDENTITY_INSERT [ActivityTypes] ON;
    EXEC(N'INSERT INTO [ActivityTypes] ([Id], [Abbreviation], [Code], [CreatedAt], [CreatedByUserId], [Description], [DisplayOrder], [InstitutionId], [IsActive], [IsSystem], [Name], [UpdatedAt], [UpdatedByUserId])
    VALUES (1, N''T'', N''THEORY'', ''2026-12-15T00:00:00Z'', NULL, NULL, 10, NULL, CAST(1 AS bit), CAST(1 AS bit), N''Teorie'', NULL, NULL),
    (2, N''Lab'', N''LAB'', ''2026-12-15T00:00:00Z'', NULL, NULL, 20, NULL, CAST(1 AS bit), CAST(1 AS bit), N''Laborator'', NULL, NULL),
    (3, N''Pr'', N''PRACTICE'', ''2026-12-15T00:00:00Z'', NULL, NULL, 30, NULL, CAST(1 AS bit), CAST(1 AS bit), N''Practică'', NULL, NULL),
    (4, N''Sem'', N''SEMINAR'', ''2026-12-15T00:00:00Z'', NULL, NULL, 40, NULL, CAST(1 AS bit), CAST(1 AS bit), N''Seminar'', NULL, NULL),
    (5, N''At'', N''WORKSHOP'', ''2026-12-15T00:00:00Z'', NULL, NULL, 50, NULL, CAST(1 AS bit), CAST(1 AS bit), N''Atelier'', NULL, NULL),
    (6, N''Proi'', N''PROJECT'', ''2026-12-15T00:00:00Z'', NULL, NULL, 60, NULL, CAST(1 AS bit), CAST(1 AS bit), N''Proiect'', NULL, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Abbreviation', N'Code', N'CreatedAt', N'CreatedByUserId', N'Description', N'DisplayOrder', N'InstitutionId', N'IsActive', N'IsSystem', N'Name', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[ActivityTypes]'))
        SET IDENTITY_INSERT [ActivityTypes] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_ActivityTypes_InstitutionId_Code] ON [ActivityTypes] ([InstitutionId], [Code]) WHERE [InstitutionId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_ActivityTypes_SystemCode] ON [ActivityTypes] ([Code]) WHERE [InstitutionId] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    CREATE INDEX [IX_SubjectActivityTypes_ActivityTypeId] ON [SubjectActivityTypes] ([ActivityTypeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    CREATE INDEX [IX_SubjectActivityTypes_SubjectId_InstitutionId] ON [SubjectActivityTypes] ([SubjectId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    CREATE INDEX [IX_SubjectRoomRequirements_RoomTypeId] ON [SubjectRoomRequirements] ([RoomTypeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    CREATE INDEX [IX_SubjectRoomRequirements_SubjectId_InstitutionId] ON [SubjectRoomRequirements] ([SubjectId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_SubjectRoomRequirements_Activity] ON [SubjectRoomRequirements] ([SubjectId], [ActivityTypeId], [RoomTypeId]) WHERE [ActivityTypeId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_SubjectRoomRequirements_General] ON [SubjectRoomRequirements] ([SubjectId], [RoomTypeId]) WHERE [ActivityTypeId] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Subjects_InstitutionId_Code] ON [Subjects] ([InstitutionId], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Subjects_InstitutionId_Name] ON [Subjects] ([InstitutionId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215143914_AddSubjectsAndActivityTypes', N'10.0.5');
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
