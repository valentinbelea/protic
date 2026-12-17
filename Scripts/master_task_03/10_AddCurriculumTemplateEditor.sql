/* =============================================================================
   ProTIC – Orar, etapa 4.1.2: editorul matriceal al template-urilor de planuri de învățământ
   Migrația EF: 20261217084954_AddCurriculumTemplateEditor
   Creează: CurriculumTemplateAreas (ariile curriculare ale planului și ordinea lor în plan),
            CurriculumTemplateComponents (componentele planului – coloanele fiecărei clase – și ordinea lor),
            CurriculumTemplateReferenceTotals (totaluri de referință pe clasă, componentă sau arie; doar se
            compară cu orele introduse, nu se adună la discipline),
            CurriculumTemplateActivityHours (distribuirea orelor unei celule pe tipuri de activitate, doar la
            template-urile instituțiilor).
   Modifică: CurriculumTemplateItems – adaugă PositionCode (poziție generică: LM1, LM2, OPT, OPTI, POS; NULL)
            și RowNumber (rândul matricei; liniile aceleiași discipline pe componente diferite au același număr),
            cu constrângerea CK_CurriculumTemplateItems_RowNumber și indexul unic filtrat
            UX_CurriculumTemplateItems_Row_Component;
            CurriculumTemplateItemHours – adaugă ValueKind (1 fix, 2 interval, 3 volum anual), IsNotApplicable
            („nu se aplică”), Requirement (obligatoriu / opțional pe celulă, NULL = ca rândul), Notes și
            MethodNotes, constrângerile CK_…_ValueKind, CK_…_Requirement, CK_…_NotApplicable (CK_…_Any este
            recreată și acceptă celulele „nu se aplică”) și cheia alternativă (Id, CurriculumTemplateId).
   Date existente: completează ValueKind (2 dacă orele au minim/maxim, 3 dacă au doar ore anuale, altfel 1)
            și RowNumber (aceeași disciplină / etichetă / arie / tip de activitate dintr-un template primește
            același rând; liniile repetate primesc rânduri distincte). Orele, liniile și template-urile existente
            nu se șterg și nu își schimbă valorile.
   Tabelele noi pornesc goale. Nu șterge tabele sau date existente.

   Precondiție: scriptul 09_AddCurriculumTemplates.sql a fost rulat (20261216145726_AddCurriculumTemplates).
   Idempotent și tranzacțional, ca 01–09.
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

IF NOT EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates')
BEGIN
    RAISERROR(N'Precondiție neîndeplinită: migrația 20261216145726_AddCurriculumTemplates nu este aplicată. Rulați mai întâi 09_AddCurriculumTemplates.sql.', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    ALTER TABLE [CurriculumTemplateItemHours] DROP CONSTRAINT [CK_CurriculumTemplateItemHours_Any];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    ALTER TABLE [CurriculumTemplateItems] ADD [PositionCode] nvarchar(10) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    ALTER TABLE [CurriculumTemplateItems] ADD [RowNumber] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    ALTER TABLE [CurriculumTemplateItemHours] ADD [IsNotApplicable] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    ALTER TABLE [CurriculumTemplateItemHours] ADD [MethodNotes] nvarchar(1000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    ALTER TABLE [CurriculumTemplateItemHours] ADD [Notes] nvarchar(500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    ALTER TABLE [CurriculumTemplateItemHours] ADD [Requirement] tinyint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    ALTER TABLE [CurriculumTemplateItemHours] ADD [ValueKind] tinyint NOT NULL DEFAULT CAST(1 AS tinyint);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    EXEC(N'UPDATE [CurriculumTemplateItemHours]
    SET [ValueKind] = CASE WHEN [MinWeeklyHours] IS NOT NULL OR [MaxWeeklyHours] IS NOT NULL THEN 2
                           WHEN [WeeklyHours] IS NULL AND [AnnualHours] IS NOT NULL THEN 3 ELSE 1 END;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    EXEC(N'WITH [x] AS (
        SELECT [Id], [CurriculumTemplateId], [StandardSubjectId], [SubjectId], [Label], [CurriculumAreaId], [ActivityTypeId],
               ROW_NUMBER() OVER (PARTITION BY [CurriculumTemplateId], [StandardSubjectId], [SubjectId], [Label], [CurriculumAreaId],
                                               [ActivityTypeId], [CurriculumComponentId] ORDER BY [DisplayOrder], [Id]) AS [Dup]
        FROM [CurriculumTemplateItems]),
    [y] AS (
        SELECT [Id], DENSE_RANK() OVER (PARTITION BY [CurriculumTemplateId]
                   ORDER BY ISNULL([StandardSubjectId], 0), ISNULL([SubjectId], 0), ISNULL([Label], N''''), ISNULL([CurriculumAreaId], 0),
                            ISNULL([ActivityTypeId], 0), [Dup]) AS [RowNumber]
        FROM [x])
    UPDATE [i] SET [RowNumber] = [y].[RowNumber]
    FROM [CurriculumTemplateItems] AS [i] JOIN [y] ON [y].[Id] = [i].[Id];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    ALTER TABLE [CurriculumTemplateItemHours] ADD CONSTRAINT [AK_CurriculumTemplateItemHours_Id_CurriculumTemplateId] UNIQUE ([Id], [CurriculumTemplateId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    CREATE TABLE [CurriculumTemplateActivityHours] (
        [Id] int NOT NULL IDENTITY,
        [CurriculumTemplateId] int NOT NULL,
        [InstitutionId] int NULL,
        [CurriculumTemplateItemHoursId] int NOT NULL,
        [ActivityTypeId] int NOT NULL,
        [WeeklyHours] decimal(5,2) NOT NULL,
        CONSTRAINT [PK_CurriculumTemplateActivityHours] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CurriculumTemplateActivityHours_Institution] CHECK ([InstitutionId] IS NOT NULL),
        CONSTRAINT [CK_CurriculumTemplateActivityHours_Values] CHECK ([WeeklyHours] BETWEEN 0 AND 60),
        CONSTRAINT [FK_CurriculumTemplateActivityHours_ActivityTypes_ActivityTypeId] FOREIGN KEY ([ActivityTypeId]) REFERENCES [ActivityTypes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CurriculumTemplateActivityHours_CurriculumTemplateItemHours_CurriculumTemplateItemHoursId_CurriculumTemplateId] FOREIGN KEY ([CurriculumTemplateItemHoursId], [CurriculumTemplateId]) REFERENCES [CurriculumTemplateItemHours] ([Id], [CurriculumTemplateId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    CREATE TABLE [CurriculumTemplateAreas] (
        [Id] int NOT NULL IDENTITY,
        [CurriculumTemplateId] int NOT NULL,
        [InstitutionId] int NULL,
        [CurriculumAreaId] int NOT NULL,
        [DisplayOrder] int NOT NULL,
        CONSTRAINT [PK_CurriculumTemplateAreas] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CurriculumTemplateAreas_DisplayOrder] CHECK ([DisplayOrder] BETWEEN 0 AND 9999),
        CONSTRAINT [FK_CurriculumTemplateAreas_CurriculumAreas_CurriculumAreaId] FOREIGN KEY ([CurriculumAreaId]) REFERENCES [CurriculumAreas] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CurriculumTemplateAreas_CurriculumTemplates_CurriculumTemplateId] FOREIGN KEY ([CurriculumTemplateId]) REFERENCES [CurriculumTemplates] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    CREATE TABLE [CurriculumTemplateComponents] (
        [Id] int NOT NULL IDENTITY,
        [CurriculumTemplateId] int NOT NULL,
        [InstitutionId] int NULL,
        [CurriculumComponentId] int NOT NULL,
        [DisplayOrder] int NOT NULL,
        CONSTRAINT [PK_CurriculumTemplateComponents] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CurriculumTemplateComponents_DisplayOrder] CHECK ([DisplayOrder] BETWEEN 0 AND 9999),
        CONSTRAINT [FK_CurriculumTemplateComponents_CurriculumComponents_CurriculumComponentId] FOREIGN KEY ([CurriculumComponentId]) REFERENCES [CurriculumComponents] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CurriculumTemplateComponents_CurriculumTemplates_CurriculumTemplateId] FOREIGN KEY ([CurriculumTemplateId]) REFERENCES [CurriculumTemplates] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    CREATE TABLE [CurriculumTemplateReferenceTotals] (
        [Id] int NOT NULL IDENTITY,
        [CurriculumTemplateId] int NOT NULL,
        [InstitutionId] int NULL,
        [CurriculumTemplateGradeId] int NOT NULL,
        [CurriculumComponentId] int NULL,
        [CurriculumAreaId] int NULL,
        [WeeklyHours] decimal(5,2) NULL,
        [MinWeeklyHours] decimal(5,2) NULL,
        [MaxWeeklyHours] decimal(5,2) NULL,
        [Notes] nvarchar(500) NULL,
        CONSTRAINT [PK_CurriculumTemplateReferenceTotals] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CurriculumTemplateReferenceTotals_Scope] CHECK ([CurriculumComponentId] IS NULL OR [CurriculumAreaId] IS NULL),
        CONSTRAINT [CK_CurriculumTemplateReferenceTotals_Values] CHECK (([WeeklyHours] IS NULL OR [WeeklyHours] BETWEEN 0 AND 60) AND ([MinWeeklyHours] IS NULL OR [MinWeeklyHours] BETWEEN 0 AND 60) AND ([MaxWeeklyHours] IS NULL OR [MaxWeeklyHours] BETWEEN 0 AND 60) AND ([MinWeeklyHours] IS NULL OR [MaxWeeklyHours] IS NULL OR [MinWeeklyHours] <= [MaxWeeklyHours]) AND ([WeeklyHours] IS NOT NULL OR [MinWeeklyHours] IS NOT NULL OR [MaxWeeklyHours] IS NOT NULL)),
        CONSTRAINT [FK_CurriculumTemplateReferenceTotals_CurriculumAreas_CurriculumAreaId] FOREIGN KEY ([CurriculumAreaId]) REFERENCES [CurriculumAreas] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CurriculumTemplateReferenceTotals_CurriculumComponents_CurriculumComponentId] FOREIGN KEY ([CurriculumComponentId]) REFERENCES [CurriculumComponents] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CurriculumTemplateReferenceTotals_CurriculumTemplateGrades_CurriculumTemplateGradeId_CurriculumTemplateId] FOREIGN KEY ([CurriculumTemplateGradeId], [CurriculumTemplateId]) REFERENCES [CurriculumTemplateGrades] ([Id], [CurriculumTemplateId]) ON DELETE CASCADE,
        CONSTRAINT [FK_CurriculumTemplateReferenceTotals_CurriculumTemplates_CurriculumTemplateId] FOREIGN KEY ([CurriculumTemplateId]) REFERENCES [CurriculumTemplates] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    CREATE UNIQUE INDEX [UX_CurriculumTemplateItems_Row_Component] ON [CurriculumTemplateItems] ([CurriculumTemplateId], [RowNumber], [CurriculumComponentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    EXEC(N'ALTER TABLE [CurriculumTemplateItems] ADD CONSTRAINT [CK_CurriculumTemplateItems_RowNumber] CHECK ([RowNumber] >= 0)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    EXEC(N'ALTER TABLE [CurriculumTemplateItemHours] ADD CONSTRAINT [CK_CurriculumTemplateItemHours_Any] CHECK ([IsNotApplicable] = 1 OR [WeeklyHours] IS NOT NULL OR [MinWeeklyHours] IS NOT NULL OR [MaxWeeklyHours] IS NOT NULL OR [AnnualHours] IS NOT NULL)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    EXEC(N'ALTER TABLE [CurriculumTemplateItemHours] ADD CONSTRAINT [CK_CurriculumTemplateItemHours_NotApplicable] CHECK ([IsNotApplicable] = 0 OR ([WeeklyHours] IS NULL AND [MinWeeklyHours] IS NULL AND [MaxWeeklyHours] IS NULL AND [AnnualHours] IS NULL))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    EXEC(N'ALTER TABLE [CurriculumTemplateItemHours] ADD CONSTRAINT [CK_CurriculumTemplateItemHours_Requirement] CHECK ([Requirement] IS NULL OR [Requirement] BETWEEN 1 AND 2)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    EXEC(N'ALTER TABLE [CurriculumTemplateItemHours] ADD CONSTRAINT [CK_CurriculumTemplateItemHours_ValueKind] CHECK ([ValueKind] BETWEEN 1 AND 3)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplateActivityHours_ActivityTypeId] ON [CurriculumTemplateActivityHours] ([ActivityTypeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CurriculumTemplateActivityHours_CurriculumTemplateItemHoursId_ActivityTypeId] ON [CurriculumTemplateActivityHours] ([CurriculumTemplateItemHoursId], [ActivityTypeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplateActivityHours_CurriculumTemplateItemHoursId_CurriculumTemplateId] ON [CurriculumTemplateActivityHours] ([CurriculumTemplateItemHoursId], [CurriculumTemplateId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplateAreas_CurriculumAreaId] ON [CurriculumTemplateAreas] ([CurriculumAreaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CurriculumTemplateAreas_CurriculumTemplateId_CurriculumAreaId] ON [CurriculumTemplateAreas] ([CurriculumTemplateId], [CurriculumAreaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplateComponents_CurriculumComponentId] ON [CurriculumTemplateComponents] ([CurriculumComponentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CurriculumTemplateComponents_CurriculumTemplateId_CurriculumComponentId] ON [CurriculumTemplateComponents] ([CurriculumTemplateId], [CurriculumComponentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplateReferenceTotals_CurriculumAreaId] ON [CurriculumTemplateReferenceTotals] ([CurriculumAreaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplateReferenceTotals_CurriculumComponentId] ON [CurriculumTemplateReferenceTotals] ([CurriculumComponentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplateReferenceTotals_CurriculumTemplateGradeId_CurriculumTemplateId] ON [CurriculumTemplateReferenceTotals] ([CurriculumTemplateGradeId], [CurriculumTemplateId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    CREATE INDEX [IX_CurriculumTemplateReferenceTotals_CurriculumTemplateId] ON [CurriculumTemplateReferenceTotals] ([CurriculumTemplateId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    CREATE UNIQUE INDEX [UX_CurriculumTemplateReferenceTotals_Scope] ON [CurriculumTemplateReferenceTotals] ([CurriculumTemplateGradeId], [CurriculumComponentId], [CurriculumAreaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217084954_AddCurriculumTemplateEditor', N'10.0.5');
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
