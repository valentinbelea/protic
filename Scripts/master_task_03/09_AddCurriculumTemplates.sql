/* =============================================================================
   ProTIC – Orar, etapa 4.1.1: catalogul global și instituțional de template-uri de planuri de învățământ
   Migrația EF: 20261216145726_AddCurriculumTemplates
   Creează: StandardNomenclatureItems (identificatori standard pentru cicluri, filiere, profiluri,
            specializări, regimuri, discipline, forme și limbi; + 67 de elemente de sistem),
            CurriculumComponents (componente ale planului; + 6 de sistem, coduri TC, CD, CDS, CDL, CS, CDEOS),
            CurriculumAreas (arii curriculare; + 7 de sistem),
            CurriculumTemplates (template-uri globale și ale instituțiilor, cu familie, versiune, stare,
            sursă și generații eligibile), CurriculumTemplateGrades (clasele template-ului),
            CurriculumTemplateItems (liniile planului), CurriculumTemplateItemHours (orele pe clasă,
            min./max., inclusiv fracționare).
   Modifică: EducationCycles, EducationTracks, Profiles, Specializations, StudyRegimes și Subjects –
            adaugă coloana opțională StandardItemId (NULL), cu index și cheie străină către
            StandardNomenclatureItems (asocierea cu identificatorul standard). Datele existente nu se
            modifică: coloana pornește NULL pentru toate rândurile.
   Template-urile pornesc goale: catalogul oficial NU este populat de acest script.
   Nu șterge tabele sau date existente.

   Precondiție: scriptul 08_AddStudentClassesAndGroups.sql a fost rulat (20261216125956_AddStudentClassesAndGroups).
   Idempotent și tranzacțional, ca 01–08.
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

IF NOT EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups')
BEGIN
    RAISERROR(N'Precondiție neîndeplinită: migrația 20261216125956_AddStudentClassesAndGroups nu este aplicată. Rulați mai întâi 08_AddStudentClassesAndGroups.sql.', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [Subjects] ADD [StandardItemId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [StudyRegimes] ADD [StandardItemId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [Specializations] ADD [StandardItemId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [Profiles] ADD [StandardItemId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [EducationTracks] ADD [StandardItemId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [EducationCycles] ADD [StandardItemId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE TABLE [CurriculumAreas] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [Description] nvarchar(500) NULL,
        [DisplayOrder] int NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_CurriculumAreas] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CurriculumAreas_DisplayOrder] CHECK ([DisplayOrder] BETWEEN 0 AND 9999)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE TABLE [CurriculumComponents] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [Description] nvarchar(500) NULL,
        [DisplayOrder] int NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_CurriculumComponents] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CurriculumComponents_DisplayOrder] CHECK ([DisplayOrder] BETWEEN 0 AND 9999)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE TABLE [CurriculumTemplates] (
        [Id] int NOT NULL IDENTITY,
        [InstitutionId] int NULL,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [VersionNumber] int NOT NULL,
        [SourceTemplateId] int NULL,
        [PreviousVersionId] int NULL,
        [Status] tinyint NOT NULL,
        [EducationCycleCode] nvarchar(20) NULL,
        [EducationTrackCode] nvarchar(20) NULL,
        [ProfileCode] nvarchar(20) NULL,
        [SpecializationCode] nvarchar(20) NULL,
        [StudyRegimeCode] nvarchar(20) NULL,
        [EducationFormCode] nvarchar(20) NOT NULL,
        [TeachingLanguageCode] nvarchar(20) NULL,
        [EntryGradeNumber] tinyint NOT NULL,
        [ApplicableFromCohortYear] smallint NULL,
        [ApplicableToCohortYear] smallint NULL,
        [EffectiveFromSchoolYear] smallint NULL,
        [EffectiveToSchoolYear] smallint NULL,
        [IsOfficial] bit NOT NULL,
        [IsModifiedFromSource] bit NOT NULL,
        [SourceDocumentName] nvarchar(300) NULL,
        [SourceDocumentNumber] nvarchar(50) NULL,
        [SourceDocumentDate] date NULL,
        [SourceAnnex] nvarchar(100) NULL,
        [SourceUrl] nvarchar(500) NULL,
        [Notes] nvarchar(4000) NULL,
        [EducationCycleId] int NULL,
        [EducationTrackId] int NULL,
        [ProfileId] int NULL,
        [SpecializationId] int NULL,
        [StudyRegimeId] int NULL,
        [PublishedAt] datetime2(0) NULL,
        [PublishedByUserId] int NULL,
        [ArchivedAt] datetime2(0) NULL,
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_CurriculumTemplates] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CurriculumTemplates_Cohorts] CHECK ([ApplicableFromCohortYear] IS NULL OR [ApplicableToCohortYear] IS NULL OR [ApplicableFromCohortYear] <= [ApplicableToCohortYear]),
        CONSTRAINT [CK_CurriculumTemplates_Effective] CHECK ([EffectiveFromSchoolYear] IS NULL OR [EffectiveToSchoolYear] IS NULL OR [EffectiveFromSchoolYear] <= [EffectiveToSchoolYear]),
        CONSTRAINT [CK_CurriculumTemplates_EntryGrade] CHECK ([EntryGradeNumber] BETWEEN 0 AND 14),
        CONSTRAINT [CK_CurriculumTemplates_GlobalScope] CHECK ([InstitutionId] IS NOT NULL OR ([EducationCycleId] IS NULL AND [EducationTrackId] IS NULL AND [ProfileId] IS NULL AND [SpecializationId] IS NULL AND [StudyRegimeId] IS NULL AND [EducationCycleCode] IS NOT NULL AND [IsModifiedFromSource] = 0)),
        CONSTRAINT [CK_CurriculumTemplates_InstitutionCycle] CHECK ([InstitutionId] IS NULL OR [EducationCycleId] IS NOT NULL),
        CONSTRAINT [CK_CurriculumTemplates_Official] CHECK ([IsOfficial] = 0 OR [InstitutionId] IS NULL),
        CONSTRAINT [CK_CurriculumTemplates_Status] CHECK ([Status] BETWEEN 1 AND 3),
        CONSTRAINT [CK_CurriculumTemplates_Version] CHECK ([VersionNumber] BETWEEN 1 AND 999),
        CONSTRAINT [CK_CurriculumTemplates_Years] CHECK (COALESCE([ApplicableFromCohortYear], 1990) BETWEEN 1990 AND 2100 AND COALESCE([ApplicableToCohortYear], 1990) BETWEEN 1990 AND 2100 AND COALESCE([EffectiveFromSchoolYear], 1990) BETWEEN 1990 AND 2100 AND COALESCE([EffectiveToSchoolYear], 1990) BETWEEN 1990 AND 2100),
        CONSTRAINT [FK_CurriculumTemplates_CurriculumTemplates_PreviousVersionId] FOREIGN KEY ([PreviousVersionId]) REFERENCES [CurriculumTemplates] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CurriculumTemplates_CurriculumTemplates_SourceTemplateId] FOREIGN KEY ([SourceTemplateId]) REFERENCES [CurriculumTemplates] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CurriculumTemplates_EducationCycles_EducationCycleId_InstitutionId] FOREIGN KEY ([EducationCycleId], [InstitutionId]) REFERENCES [EducationCycles] ([Id], [InstitutionId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CurriculumTemplates_EducationTracks_EducationTrackId_InstitutionId] FOREIGN KEY ([EducationTrackId], [InstitutionId]) REFERENCES [EducationTracks] ([Id], [InstitutionId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CurriculumTemplates_Institutions_InstitutionId] FOREIGN KEY ([InstitutionId]) REFERENCES [Institutions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CurriculumTemplates_Profiles_ProfileId_InstitutionId] FOREIGN KEY ([ProfileId], [InstitutionId]) REFERENCES [Profiles] ([Id], [InstitutionId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CurriculumTemplates_Specializations_SpecializationId_InstitutionId] FOREIGN KEY ([SpecializationId], [InstitutionId]) REFERENCES [Specializations] ([Id], [InstitutionId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CurriculumTemplates_StudyRegimes_StudyRegimeId_InstitutionId] FOREIGN KEY ([StudyRegimeId], [InstitutionId]) REFERENCES [StudyRegimes] ([Id], [InstitutionId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE TABLE [StandardNomenclatureItems] (
        [Id] int NOT NULL IDENTITY,
        [Kind] tinyint NOT NULL,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [ShortName] nvarchar(30) NULL,
        [Description] nvarchar(500) NULL,
        [ParentId] int NULL,
        [GradeFrom] tinyint NULL,
        [GradeTo] tinyint NULL,
        [DisplayOrder] int NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_StandardNomenclatureItems] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_StandardNomenclatureItems_DisplayOrder] CHECK ([DisplayOrder] BETWEEN 0 AND 9999),
        CONSTRAINT [CK_StandardNomenclatureItems_Grades] CHECK (([Kind] = 1 AND [GradeFrom] IS NOT NULL AND [GradeTo] IS NOT NULL AND [GradeFrom] <= [GradeTo] AND [GradeTo] <= 14) OR ([Kind] <> 1 AND [GradeFrom] IS NULL AND [GradeTo] IS NULL)),
        CONSTRAINT [CK_StandardNomenclatureItems_Kind] CHECK ([Kind] BETWEEN 1 AND 8),
        CONSTRAINT [CK_StandardNomenclatureItems_Parent] CHECK (([Kind] IN (3, 4) AND [ParentId] IS NOT NULL) OR ([Kind] NOT IN (3, 4) AND [ParentId] IS NULL)),
        CONSTRAINT [FK_StandardNomenclatureItems_StandardNomenclatureItems_ParentId] FOREIGN KEY ([ParentId]) REFERENCES [StandardNomenclatureItems] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE TABLE [CurriculumTemplateGrades] (
        [Id] int NOT NULL IDENTITY,
        [CurriculumTemplateId] int NOT NULL,
        [InstitutionId] int NULL,
        [GradeNumber] tinyint NOT NULL,
        [DisplayOrder] int NOT NULL,
        [Notes] nvarchar(500) NULL,
        CONSTRAINT [PK_CurriculumTemplateGrades] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_CurriculumTemplateGrades_Id_CurriculumTemplateId] UNIQUE ([Id], [CurriculumTemplateId]),
        CONSTRAINT [CK_CurriculumTemplateGrades_DisplayOrder] CHECK ([DisplayOrder] BETWEEN 0 AND 9999),
        CONSTRAINT [CK_CurriculumTemplateGrades_GradeNumber] CHECK ([GradeNumber] BETWEEN 0 AND 14),
        CONSTRAINT [FK_CurriculumTemplateGrades_CurriculumTemplates_CurriculumTemplateId] FOREIGN KEY ([CurriculumTemplateId]) REFERENCES [CurriculumTemplates] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE TABLE [CurriculumTemplateItems] (
        [Id] int NOT NULL IDENTITY,
        [CurriculumTemplateId] int NOT NULL,
        [InstitutionId] int NULL,
        [CurriculumAreaId] int NULL,
        [CurriculumComponentId] int NULL,
        [StandardSubjectId] int NULL,
        [SubjectId] int NULL,
        [Label] nvarchar(150) NULL,
        [ActivityTypeId] int NULL,
        [Requirement] tinyint NOT NULL,
        [DisplayOrder] int NOT NULL,
        [Notes] nvarchar(1000) NULL,
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_CurriculumTemplateItems] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_CurriculumTemplateItems_Id_CurriculumTemplateId] UNIQUE ([Id], [CurriculumTemplateId]),
        CONSTRAINT [CK_CurriculumTemplateItems_DisplayOrder] CHECK ([DisplayOrder] BETWEEN 0 AND 9999),
        CONSTRAINT [CK_CurriculumTemplateItems_GlobalSubject] CHECK ([InstitutionId] IS NOT NULL OR [SubjectId] IS NULL),
        CONSTRAINT [CK_CurriculumTemplateItems_Requirement] CHECK ([Requirement] BETWEEN 1 AND 2),
        CONSTRAINT [CK_CurriculumTemplateItems_Subject] CHECK ([StandardSubjectId] IS NOT NULL OR [SubjectId] IS NOT NULL OR LEN([Label]) > 0),
        CONSTRAINT [FK_CurriculumTemplateItems_ActivityTypes_ActivityTypeId] FOREIGN KEY ([ActivityTypeId]) REFERENCES [ActivityTypes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CurriculumTemplateItems_CurriculumAreas_CurriculumAreaId] FOREIGN KEY ([CurriculumAreaId]) REFERENCES [CurriculumAreas] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CurriculumTemplateItems_CurriculumComponents_CurriculumComponentId] FOREIGN KEY ([CurriculumComponentId]) REFERENCES [CurriculumComponents] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CurriculumTemplateItems_CurriculumTemplates_CurriculumTemplateId] FOREIGN KEY ([CurriculumTemplateId]) REFERENCES [CurriculumTemplates] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_CurriculumTemplateItems_StandardNomenclatureItems_StandardSubjectId] FOREIGN KEY ([StandardSubjectId]) REFERENCES [StandardNomenclatureItems] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CurriculumTemplateItems_Subjects_SubjectId_InstitutionId] FOREIGN KEY ([SubjectId], [InstitutionId]) REFERENCES [Subjects] ([Id], [InstitutionId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE TABLE [CurriculumTemplateItemHours] (
        [Id] int NOT NULL IDENTITY,
        [CurriculumTemplateId] int NOT NULL,
        [InstitutionId] int NULL,
        [CurriculumTemplateItemId] int NOT NULL,
        [CurriculumTemplateGradeId] int NOT NULL,
        [WeeklyHours] decimal(5,2) NULL,
        [MinWeeklyHours] decimal(5,2) NULL,
        [MaxWeeklyHours] decimal(5,2) NULL,
        [AnnualHours] smallint NULL,
        CONSTRAINT [PK_CurriculumTemplateItemHours] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CurriculumTemplateItemHours_Any] CHECK ([WeeklyHours] IS NOT NULL OR [MinWeeklyHours] IS NOT NULL OR [MaxWeeklyHours] IS NOT NULL OR [AnnualHours] IS NOT NULL),
        CONSTRAINT [CK_CurriculumTemplateItemHours_Interval] CHECK (([MinWeeklyHours] IS NULL OR [MaxWeeklyHours] IS NULL OR [MinWeeklyHours] <= [MaxWeeklyHours]) AND ([WeeklyHours] IS NULL OR [MinWeeklyHours] IS NULL OR [WeeklyHours] >= [MinWeeklyHours]) AND ([WeeklyHours] IS NULL OR [MaxWeeklyHours] IS NULL OR [WeeklyHours] <= [MaxWeeklyHours])),
        CONSTRAINT [CK_CurriculumTemplateItemHours_Values] CHECK (([WeeklyHours] IS NULL OR [WeeklyHours] BETWEEN 0 AND 60) AND ([MinWeeklyHours] IS NULL OR [MinWeeklyHours] BETWEEN 0 AND 60) AND ([MaxWeeklyHours] IS NULL OR [MaxWeeklyHours] BETWEEN 0 AND 60) AND ([AnnualHours] IS NULL OR [AnnualHours] BETWEEN 0 AND 2000)),
        CONSTRAINT [FK_CurriculumTemplateItemHours_CurriculumTemplateGrades_CurriculumTemplateGradeId_CurriculumTemplateId] FOREIGN KEY ([CurriculumTemplateGradeId], [CurriculumTemplateId]) REFERENCES [CurriculumTemplateGrades] ([Id], [CurriculumTemplateId]),
        CONSTRAINT [FK_CurriculumTemplateItemHours_CurriculumTemplateItems_CurriculumTemplateItemId_CurriculumTemplateId] FOREIGN KEY ([CurriculumTemplateItemId], [CurriculumTemplateId]) REFERENCES [CurriculumTemplateItems] ([Id], [CurriculumTemplateId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'Description', N'DisplayOrder', N'IsActive', N'Name', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[CurriculumAreas]'))
        SET IDENTITY_INSERT [CurriculumAreas] ON;
    EXEC(N'INSERT INTO [CurriculumAreas] ([Id], [Code], [CreatedAt], [CreatedByUserId], [Description], [DisplayOrder], [IsActive], [Name], [UpdatedAt], [UpdatedByUserId])
    VALUES (1, N''LC'', ''2026-12-17T00:00:00Z'', NULL, NULL, 10, CAST(1 AS bit), N''Limbă și comunicare'', NULL, NULL),
    (2, N''MSN'', ''2026-12-17T00:00:00Z'', NULL, NULL, 20, CAST(1 AS bit), N''Matematică și științe ale naturii'', NULL, NULL),
    (3, N''OS'', ''2026-12-17T00:00:00Z'', NULL, NULL, 30, CAST(1 AS bit), N''Om și societate'', NULL, NULL),
    (4, N''ARTE'', ''2026-12-17T00:00:00Z'', NULL, NULL, 40, CAST(1 AS bit), N''Arte'', NULL, NULL),
    (5, N''EFS'', ''2026-12-17T00:00:00Z'', NULL, NULL, 50, CAST(1 AS bit), N''Educație fizică, sport și sănătate'', NULL, NULL),
    (6, N''TEH'', ''2026-12-17T00:00:00Z'', NULL, NULL, 60, CAST(1 AS bit), N''Tehnologii'', NULL, NULL),
    (7, N''CO'', ''2026-12-17T00:00:00Z'', NULL, NULL, 70, CAST(1 AS bit), N''Consiliere și orientare'', NULL, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'Description', N'DisplayOrder', N'IsActive', N'Name', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[CurriculumAreas]'))
        SET IDENTITY_INSERT [CurriculumAreas] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'Description', N'DisplayOrder', N'IsActive', N'Name', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[CurriculumComponents]'))
        SET IDENTITY_INSERT [CurriculumComponents] ON;
    EXEC(N'INSERT INTO [CurriculumComponents] ([Id], [Code], [CreatedAt], [CreatedByUserId], [Description], [DisplayOrder], [IsActive], [Name], [UpdatedAt], [UpdatedByUserId])
    VALUES (1, N''TC'', ''2026-12-17T00:00:00Z'', NULL, NULL, 10, CAST(1 AS bit), N''Trunchi comun'', NULL, NULL),
    (2, N''CD'', ''2026-12-17T00:00:00Z'', NULL, NULL, 20, CAST(1 AS bit), N''Curriculum diferențiat'', NULL, NULL),
    (3, N''CDS'', ''2026-12-17T00:00:00Z'', NULL, NULL, 30, CAST(1 AS bit), N''Curriculum la decizia școlii'', NULL, NULL),
    (4, N''CDL'', ''2026-12-17T00:00:00Z'', NULL, NULL, 40, CAST(1 AS bit), N''Curriculum în dezvoltare locală'', NULL, NULL),
    (5, N''CS'', ''2026-12-17T00:00:00Z'', NULL, NULL, 50, CAST(1 AS bit), N''Curriculum de specialitate'', NULL, NULL),
    (6, N''CDEOS'', ''2026-12-17T00:00:00Z'', NULL, NULL, 60, CAST(1 AS bit), N''Curriculum la decizia elevului din oferta școlii'', NULL, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'Description', N'DisplayOrder', N'IsActive', N'Name', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[CurriculumComponents]'))
        SET IDENTITY_INSERT [CurriculumComponents] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'Description', N'DisplayOrder', N'GradeFrom', N'GradeTo', N'IsActive', N'Kind', N'Name', N'ParentId', N'ShortName', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[StandardNomenclatureItems]'))
        SET IDENTITY_INSERT [StandardNomenclatureItems] ON;
    EXEC(N'INSERT INTO [StandardNomenclatureItems] ([Id], [Code], [CreatedAt], [CreatedByUserId], [Description], [DisplayOrder], [GradeFrom], [GradeTo], [IsActive], [Kind], [Name], [ParentId], [ShortName], [UpdatedAt], [UpdatedByUserId])
    VALUES (1, N''PRI'', ''2026-12-17T00:00:00Z'', NULL, NULL, 10, CAST(0 AS tinyint), CAST(4 AS tinyint), CAST(1 AS bit), CAST(1 AS tinyint), N''Învățământ primar'', NULL, NULL, NULL, NULL),
    (2, N''GIM'', ''2026-12-17T00:00:00Z'', NULL, NULL, 20, CAST(5 AS tinyint), CAST(8 AS tinyint), CAST(1 AS bit), CAST(1 AS tinyint), N''Învățământ gimnazial'', NULL, NULL, NULL, NULL),
    (3, N''LIC'', ''2026-12-17T00:00:00Z'', NULL, NULL, 30, CAST(9 AS tinyint), CAST(12 AS tinyint), CAST(1 AS bit), CAST(1 AS tinyint), N''Învățământ liceal'', NULL, NULL, NULL, NULL),
    (11, N''TEO'', ''2026-12-17T00:00:00Z'', NULL, NULL, 40, NULL, NULL, CAST(1 AS bit), CAST(2 AS tinyint), N''Teoretică'', NULL, NULL, NULL, NULL),
    (12, N''TEH'', ''2026-12-17T00:00:00Z'', NULL, NULL, 50, NULL, NULL, CAST(1 AS bit), CAST(2 AS tinyint), N''Tehnologică'', NULL, NULL, NULL, NULL),
    (13, N''VOC'', ''2026-12-17T00:00:00Z'', NULL, NULL, 60, NULL, NULL, CAST(1 AS bit), CAST(2 AS tinyint), N''Vocațională'', NULL, NULL, NULL, NULL),
    (51, N''NORMAL'', ''2026-12-17T00:00:00Z'', NULL, NULL, 210, NULL, NULL, CAST(1 AS bit), CAST(5 AS tinyint), N''Normal'', NULL, NULL, NULL, NULL),
    (52, N''INTENSIV'', ''2026-12-17T00:00:00Z'', NULL, NULL, 220, NULL, NULL, CAST(1 AS bit), CAST(5 AS tinyint), N''Intensiv'', NULL, NULL, NULL, NULL),
    (53, N''BILINGV'', ''2026-12-17T00:00:00Z'', NULL, NULL, 230, NULL, NULL, CAST(1 AS bit), CAST(5 AS tinyint), N''Bilingv'', NULL, NULL, NULL, NULL),
    (101, N''LLR'', ''2026-12-17T00:00:00Z'', NULL, NULL, 270, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Limba și literatura română'', NULL, N''Rom'', NULL, NULL),
    (102, N''MATE'', ''2026-12-17T00:00:00Z'', NULL, NULL, 280, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Matematică'', NULL, N''Mat'', NULL, NULL),
    (103, N''INFO'', ''2026-12-17T00:00:00Z'', NULL, NULL, 290, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Informatică'', NULL, N''Info'', NULL, NULL),
    (104, N''TIC'', ''2026-12-17T00:00:00Z'', NULL, NULL, 300, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Tehnologia informației și a comunicațiilor'', NULL, N''TIC'', NULL, NULL),
    (105, N''INFOTIC'', ''2026-12-17T00:00:00Z'', NULL, NULL, 310, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Informatică și TIC'', NULL, N''Info-TIC'', NULL, NULL),
    (106, N''FIZ'', ''2026-12-17T00:00:00Z'', NULL, NULL, 320, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Fizică'', NULL, N''Fiz'', NULL, NULL),
    (107, N''CHIM'', ''2026-12-17T00:00:00Z'', NULL, NULL, 330, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Chimie'', NULL, N''Chim'', NULL, NULL),
    (108, N''BIO'', ''2026-12-17T00:00:00Z'', NULL, NULL, 340, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Biologie'', NULL, N''Bio'', NULL, NULL),
    (109, N''IST'', ''2026-12-17T00:00:00Z'', NULL, NULL, 350, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Istorie'', NULL, N''Ist'', NULL, NULL),
    (110, N''GEO'', ''2026-12-17T00:00:00Z'', NULL, NULL, 360, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Geografie'', NULL, N''Geo'', NULL, NULL),
    (111, N''ENG'', ''2026-12-17T00:00:00Z'', NULL, NULL, 370, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Limba engleză'', NULL, N''Engl'', NULL, NULL),
    (112, N''FRA'', ''2026-12-17T00:00:00Z'', NULL, NULL, 380, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Limba franceză'', NULL, N''Fr'', NULL, NULL),
    (113, N''GER'', ''2026-12-17T00:00:00Z'', NULL, NULL, 390, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Limba germană'', NULL, N''Germ'', NULL, NULL),
    (114, N''SPA'', ''2026-12-17T00:00:00Z'', NULL, NULL, 400, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Limba spaniolă'', NULL, N''Sp'', NULL, NULL),
    (115, N''EFS'', ''2026-12-17T00:00:00Z'', NULL, NULL, 410, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Educație fizică și sport'', NULL, N''EFS'', NULL, NULL),
    (116, N''MUZ'', ''2026-12-17T00:00:00Z'', NULL, NULL, 420, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Educație muzicală'', NULL, N''Muz'', NULL, NULL),
    (117, N''PLAST'', ''2026-12-17T00:00:00Z'', NULL, NULL, 430, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Educație plastică'', NULL, N''Plast'', NULL, NULL),
    (118, N''TEHN'', ''2026-12-17T00:00:00Z'', NULL, NULL, 440, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Educație tehnologică'', NULL, N''Tehn'', NULL, NULL),
    (119, N''EDSOC'', ''2026-12-17T00:00:00Z'', NULL, NULL, 450, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Educație socială'', NULL, N''Ed.soc'', NULL, NULL),
    (120, N''REL'', ''2026-12-17T00:00:00Z'', NULL, NULL, 460, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Religie'', NULL, N''Rel'', NULL, NULL),
    (121, N''LOG'', ''2026-12-17T00:00:00Z'', NULL, NULL, 470, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Logică'', NULL, N''Log'', NULL, NULL),
    (122, N''PSIH'', ''2026-12-17T00:00:00Z'', NULL, NULL, 480, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Psihologie'', NULL, N''Psih'', NULL, NULL),
    (123, N''ECON'', ''2026-12-17T00:00:00Z'', NULL, NULL, 490, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Economie'', NULL, N''Ec'', NULL, NULL),
    (124, N''SOC'', ''2026-12-17T00:00:00Z'', NULL, NULL, 500, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Sociologie'', NULL, N''Soc'', NULL, NULL),
    (125, N''FIL'', ''2026-12-17T00:00:00Z'', NULL, NULL, 510, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Filosofie'', NULL, N''Fil'', NULL, NULL),
    (126, N''CONS'', ''2026-12-17T00:00:00Z'', NULL, NULL, 520, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Consiliere și orientare'', NULL, N''Cons'', NULL, NULL),
    (127, N''DIR'', ''2026-12-17T00:00:00Z'', NULL, NULL, 530, NULL, NULL, CAST(1 AS bit), CAST(6 AS tinyint), N''Dirigenție'', NULL, N''Dir'', NULL, NULL),
    (201, N''ZI'', ''2026-12-17T00:00:00Z'', NULL, NULL, 240, NULL, NULL, CAST(1 AS bit), CAST(7 AS tinyint), N''Cu frecvență – cursuri de zi'', NULL, NULL, NULL, NULL),
    (202, N''SERAL'', ''2026-12-17T00:00:00Z'', NULL, NULL, 250, NULL, NULL, CAST(1 AS bit), CAST(7 AS tinyint), N''Cu frecvență – cursuri serale'', NULL, NULL, NULL, NULL),
    (203, N''FR'', ''2026-12-17T00:00:00Z'', NULL, NULL, 260, NULL, NULL, CAST(1 AS bit), CAST(7 AS tinyint), N''Cu frecvență redusă'', NULL, NULL, NULL, NULL),
    (301, N''RO'', ''2026-12-17T00:00:00Z'', NULL, NULL, 540, NULL, NULL, CAST(1 AS bit), CAST(8 AS tinyint), N''Română'', NULL, NULL, NULL, NULL),
    (302, N''HU'', ''2026-12-17T00:00:00Z'', NULL, NULL, 550, NULL, NULL, CAST(1 AS bit), CAST(8 AS tinyint), N''Maghiară'', NULL, NULL, NULL, NULL),
    (303, N''DE'', ''2026-12-17T00:00:00Z'', NULL, NULL, 560, NULL, NULL, CAST(1 AS bit), CAST(8 AS tinyint), N''Germană'', NULL, NULL, NULL, NULL);
    INSERT INTO [StandardNomenclatureItems] ([Id], [Code], [CreatedAt], [CreatedByUserId], [Description], [DisplayOrder], [GradeFrom], [GradeTo], [IsActive], [Kind], [Name], [ParentId], [ShortName], [UpdatedAt], [UpdatedByUserId])
    VALUES (304, N''UK'', ''2026-12-17T00:00:00Z'', NULL, NULL, 570, NULL, NULL, CAST(1 AS bit), CAST(8 AS tinyint), N''Ucraineană'', NULL, NULL, NULL, NULL),
    (305, N''SR'', ''2026-12-17T00:00:00Z'', NULL, NULL, 580, NULL, NULL, CAST(1 AS bit), CAST(8 AS tinyint), N''Sârbă'', NULL, NULL, NULL, NULL),
    (306, N''SK'', ''2026-12-17T00:00:00Z'', NULL, NULL, 590, NULL, NULL, CAST(1 AS bit), CAST(8 AS tinyint), N''Slovacă'', NULL, NULL, NULL, NULL),
    (307, N''CS'', ''2026-12-17T00:00:00Z'', NULL, NULL, 600, NULL, NULL, CAST(1 AS bit), CAST(8 AS tinyint), N''Cehă'', NULL, NULL, NULL, NULL),
    (308, N''HR'', ''2026-12-17T00:00:00Z'', NULL, NULL, 610, NULL, NULL, CAST(1 AS bit), CAST(8 AS tinyint), N''Croată'', NULL, NULL, NULL, NULL),
    (309, N''BG'', ''2026-12-17T00:00:00Z'', NULL, NULL, 620, NULL, NULL, CAST(1 AS bit), CAST(8 AS tinyint), N''Bulgară'', NULL, NULL, NULL, NULL),
    (310, N''TR'', ''2026-12-17T00:00:00Z'', NULL, NULL, 630, NULL, NULL, CAST(1 AS bit), CAST(8 AS tinyint), N''Turcă'', NULL, NULL, NULL, NULL),
    (311, N''EN'', ''2026-12-17T00:00:00Z'', NULL, NULL, 640, NULL, NULL, CAST(1 AS bit), CAST(8 AS tinyint), N''Engleză'', NULL, NULL, NULL, NULL),
    (312, N''FR'', ''2026-12-17T00:00:00Z'', NULL, NULL, 650, NULL, NULL, CAST(1 AS bit), CAST(8 AS tinyint), N''Franceză'', NULL, NULL, NULL, NULL),
    (313, N''ES'', ''2026-12-17T00:00:00Z'', NULL, NULL, 660, NULL, NULL, CAST(1 AS bit), CAST(8 AS tinyint), N''Spaniolă'', NULL, NULL, NULL, NULL),
    (314, N''IT'', ''2026-12-17T00:00:00Z'', NULL, NULL, 670, NULL, NULL, CAST(1 AS bit), CAST(8 AS tinyint), N''Italiană'', NULL, NULL, NULL, NULL),
    (21, N''REAL'', ''2026-12-17T00:00:00Z'', NULL, NULL, 70, NULL, NULL, CAST(1 AS bit), CAST(3 AS tinyint), N''Real'', 11, NULL, NULL, NULL),
    (22, N''UMAN'', ''2026-12-17T00:00:00Z'', NULL, NULL, 80, NULL, NULL, CAST(1 AS bit), CAST(3 AS tinyint), N''Umanist'', 11, NULL, NULL, NULL),
    (23, N''TEHNIC'', ''2026-12-17T00:00:00Z'', NULL, NULL, 90, NULL, NULL, CAST(1 AS bit), CAST(3 AS tinyint), N''Tehnic'', 12, NULL, NULL, NULL),
    (24, N''SERV'', ''2026-12-17T00:00:00Z'', NULL, NULL, 100, NULL, NULL, CAST(1 AS bit), CAST(3 AS tinyint), N''Servicii'', 12, NULL, NULL, NULL),
    (25, N''RNPM'', ''2026-12-17T00:00:00Z'', NULL, NULL, 110, NULL, NULL, CAST(1 AS bit), CAST(3 AS tinyint), N''Resurse naturale și protecția mediului'', 12, NULL, NULL, NULL),
    (26, N''ART'', ''2026-12-17T00:00:00Z'', NULL, NULL, 120, NULL, NULL, CAST(1 AS bit), CAST(3 AS tinyint), N''Artistic'', 13, NULL, NULL, NULL),
    (27, N''SPORT'', ''2026-12-17T00:00:00Z'', NULL, NULL, 130, NULL, NULL, CAST(1 AS bit), CAST(3 AS tinyint), N''Sportiv'', 13, NULL, NULL, NULL),
    (28, N''PED'', ''2026-12-17T00:00:00Z'', NULL, NULL, 140, NULL, NULL, CAST(1 AS bit), CAST(3 AS tinyint), N''Pedagogic'', 13, NULL, NULL, NULL),
    (29, N''TEOL'', ''2026-12-17T00:00:00Z'', NULL, NULL, 150, NULL, NULL, CAST(1 AS bit), CAST(3 AS tinyint), N''Teologic'', 13, NULL, NULL, NULL),
    (30, N''MIL'', ''2026-12-17T00:00:00Z'', NULL, NULL, 160, NULL, NULL, CAST(1 AS bit), CAST(3 AS tinyint), N''Militar'', 13, NULL, NULL, NULL),
    (41, N''MI'', ''2026-12-17T00:00:00Z'', NULL, NULL, 170, NULL, NULL, CAST(1 AS bit), CAST(4 AS tinyint), N''Matematică-informatică'', 21, N''Mate-info'', NULL, NULL),
    (42, N''SN'', ''2026-12-17T00:00:00Z'', NULL, NULL, 180, NULL, NULL, CAST(1 AS bit), CAST(4 AS tinyint), N''Științe ale naturii'', 21, N''Șt. naturii'', NULL, NULL),
    (43, N''FIL'', ''2026-12-17T00:00:00Z'', NULL, NULL, 190, NULL, NULL, CAST(1 AS bit), CAST(4 AS tinyint), N''Filologie'', 22, N''Filologie'', NULL, NULL),
    (44, N''SS'', ''2026-12-17T00:00:00Z'', NULL, NULL, 200, NULL, NULL, CAST(1 AS bit), CAST(4 AS tinyint), N''Științe sociale'', 22, N''Șt. sociale'', NULL, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAt', N'CreatedByUserId', N'Description', N'DisplayOrder', N'GradeFrom', N'GradeTo', N'IsActive', N'Kind', N'Name', N'ParentId', N'ShortName', N'UpdatedAt', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[StandardNomenclatureItems]'))
        SET IDENTITY_INSERT [StandardNomenclatureItems] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_Subjects_StandardItemId] ON [Subjects] ([StandardItemId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Subjects_StandardItem] ON [Subjects] ([InstitutionId], [StandardItemId]) WHERE [StandardItemId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_StudyRegimes_StandardItemId] ON [StudyRegimes] ([StandardItemId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_StudyRegimes_StandardItem] ON [StudyRegimes] ([InstitutionId], [StandardItemId]) WHERE [StandardItemId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_Specializations_StandardItemId] ON [Specializations] ([StandardItemId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Specializations_StandardItem] ON [Specializations] ([InstitutionId], [StandardItemId]) WHERE [StandardItemId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_Profiles_StandardItemId] ON [Profiles] ([StandardItemId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Profiles_StandardItem] ON [Profiles] ([InstitutionId], [StandardItemId]) WHERE [StandardItemId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_EducationTracks_StandardItemId] ON [EducationTracks] ([StandardItemId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_EducationTracks_StandardItem] ON [EducationTracks] ([InstitutionId], [StandardItemId]) WHERE [StandardItemId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_EducationCycles_StandardItemId] ON [EducationCycles] ([StandardItemId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_EducationCycles_StandardItem] ON [EducationCycles] ([InstitutionId], [StandardItemId]) WHERE [StandardItemId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CurriculumAreas_Code] ON [CurriculumAreas] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CurriculumAreas_Name] ON [CurriculumAreas] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CurriculumComponents_Code] ON [CurriculumComponents] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CurriculumComponents_Name] ON [CurriculumComponents] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CurriculumTemplateGrades_CurriculumTemplateId_GradeNumber] ON [CurriculumTemplateGrades] ([CurriculumTemplateId], [GradeNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplateItemHours_CurriculumTemplateGradeId_CurriculumTemplateId] ON [CurriculumTemplateItemHours] ([CurriculumTemplateGradeId], [CurriculumTemplateId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CurriculumTemplateItemHours_CurriculumTemplateItemId_CurriculumTemplateGradeId] ON [CurriculumTemplateItemHours] ([CurriculumTemplateItemId], [CurriculumTemplateGradeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplateItemHours_CurriculumTemplateItemId_CurriculumTemplateId] ON [CurriculumTemplateItemHours] ([CurriculumTemplateItemId], [CurriculumTemplateId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplateItems_ActivityTypeId] ON [CurriculumTemplateItems] ([ActivityTypeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplateItems_CurriculumAreaId] ON [CurriculumTemplateItems] ([CurriculumAreaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplateItems_CurriculumComponentId] ON [CurriculumTemplateItems] ([CurriculumComponentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplateItems_CurriculumTemplateId_DisplayOrder] ON [CurriculumTemplateItems] ([CurriculumTemplateId], [DisplayOrder]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplateItems_StandardSubjectId] ON [CurriculumTemplateItems] ([StandardSubjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplateItems_SubjectId_InstitutionId] ON [CurriculumTemplateItems] ([SubjectId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplates_EducationCycleId_InstitutionId] ON [CurriculumTemplates] ([EducationCycleId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplates_EducationTrackId_InstitutionId] ON [CurriculumTemplates] ([EducationTrackId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_CurriculumTemplates_PreviousVersionId] ON [CurriculumTemplates] ([PreviousVersionId]) WHERE [PreviousVersionId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplates_ProfileId_InstitutionId] ON [CurriculumTemplates] ([ProfileId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplates_Source] ON [CurriculumTemplates] ([InstitutionId], [SourceTemplateId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplates_SourceTemplateId] ON [CurriculumTemplates] ([SourceTemplateId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplates_SpecializationId_InstitutionId] ON [CurriculumTemplates] ([SpecializationId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplates_Status_EducationCycleCode] ON [CurriculumTemplates] ([Status], [EducationCycleCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplates_StudyRegimeId_InstitutionId] ON [CurriculumTemplates] ([StudyRegimeId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE UNIQUE INDEX [UX_CurriculumTemplates_Family_Version] ON [CurriculumTemplates] ([InstitutionId], [Code], [VersionNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StandardNomenclatureItems_Kind_Code] ON [StandardNomenclatureItems] ([Kind], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    CREATE INDEX [IX_StandardNomenclatureItems_ParentId] ON [StandardNomenclatureItems] ([ParentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [EducationCycles] ADD CONSTRAINT [FK_EducationCycles_StandardNomenclatureItems_StandardItemId] FOREIGN KEY ([StandardItemId]) REFERENCES [StandardNomenclatureItems] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [EducationTracks] ADD CONSTRAINT [FK_EducationTracks_StandardNomenclatureItems_StandardItemId] FOREIGN KEY ([StandardItemId]) REFERENCES [StandardNomenclatureItems] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [Profiles] ADD CONSTRAINT [FK_Profiles_StandardNomenclatureItems_StandardItemId] FOREIGN KEY ([StandardItemId]) REFERENCES [StandardNomenclatureItems] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [Specializations] ADD CONSTRAINT [FK_Specializations_StandardNomenclatureItems_StandardItemId] FOREIGN KEY ([StandardItemId]) REFERENCES [StandardNomenclatureItems] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [StudyRegimes] ADD CONSTRAINT [FK_StudyRegimes_StandardNomenclatureItems_StandardItemId] FOREIGN KEY ([StandardItemId]) REFERENCES [StandardNomenclatureItems] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [Subjects] ADD CONSTRAINT [FK_Subjects_StandardNomenclatureItems_StandardItemId] FOREIGN KEY ([StandardItemId]) REFERENCES [StandardNomenclatureItems] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261216145726_AddCurriculumTemplates', N'10.0.5');
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
