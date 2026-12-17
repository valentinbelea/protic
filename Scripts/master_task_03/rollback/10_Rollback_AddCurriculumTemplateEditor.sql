/* =============================================================================
   ROLLBACK etapa 4.1.2 – ATENȚIE: ȘTERGE tabelele CurriculumTemplateAreas, CurriculumTemplateComponents,
   CurriculumTemplateReferenceTotals și CurriculumTemplateActivityHours cu toate datele lor (ordinea ariilor
   și componentelor din planuri, totalurile de referință, distribuirea orelor pe tipuri de activitate).
   ȘTERGE celulele marcate „nu se aplică” (CurriculumTemplateItemHours cu IsNotApplicable = 1) și elimină
   coloanele PositionCode și RowNumber din CurriculumTemplateItems și ValueKind, IsNotApplicable,
   Requirement, Notes, MethodNotes din CurriculumTemplateItemHours – se pierd tipul valorilor, cerința și
   observațiile pe celule, pozițiile generice și gruparea liniilor pe rânduri (liniile și orele rămân).
   Rulați doar dacă trebuie anulată instalarea și după backup.
   Precondiție: rollback-ul etapei 4.1.3 a fost rulat mai întâi.
   Readuce baza la migrația 20261216145726_AddCurriculumTemplates.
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

IF EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261217125246_AddCurriculumCatalogSync')
BEGIN
    RAISERROR(N'Rulați mai întâi rollback/11_Rollback_AddCurriculumCatalogSync.sql (migrația 20261217125246_AddCurriculumCatalogSync este încă aplicată).', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    EXEC(N'DELETE FROM [CurriculumTemplateItemHours] WHERE [IsNotApplicable] = 1;');
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    DROP TABLE [CurriculumTemplateActivityHours];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    DROP TABLE [CurriculumTemplateAreas];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    DROP TABLE [CurriculumTemplateComponents];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    DROP TABLE [CurriculumTemplateReferenceTotals];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    DROP INDEX [UX_CurriculumTemplateItems_Row_Component] ON [CurriculumTemplateItems];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    ALTER TABLE [CurriculumTemplateItems] DROP CONSTRAINT [CK_CurriculumTemplateItems_RowNumber];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    ALTER TABLE [CurriculumTemplateItemHours] DROP CONSTRAINT [AK_CurriculumTemplateItemHours_Id_CurriculumTemplateId];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    ALTER TABLE [CurriculumTemplateItemHours] DROP CONSTRAINT [CK_CurriculumTemplateItemHours_Any];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    ALTER TABLE [CurriculumTemplateItemHours] DROP CONSTRAINT [CK_CurriculumTemplateItemHours_NotApplicable];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    ALTER TABLE [CurriculumTemplateItemHours] DROP CONSTRAINT [CK_CurriculumTemplateItemHours_Requirement];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    ALTER TABLE [CurriculumTemplateItemHours] DROP CONSTRAINT [CK_CurriculumTemplateItemHours_ValueKind];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CurriculumTemplateItems]') AND [c].[name] = N'PositionCode');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [CurriculumTemplateItems] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [CurriculumTemplateItems] DROP COLUMN [PositionCode];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CurriculumTemplateItems]') AND [c].[name] = N'RowNumber');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [CurriculumTemplateItems] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [CurriculumTemplateItems] DROP COLUMN [RowNumber];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    DECLARE @var2 nvarchar(max);
    SELECT @var2 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CurriculumTemplateItemHours]') AND [c].[name] = N'IsNotApplicable');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [CurriculumTemplateItemHours] DROP CONSTRAINT ' + @var2 + ';');
    ALTER TABLE [CurriculumTemplateItemHours] DROP COLUMN [IsNotApplicable];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    DECLARE @var3 nvarchar(max);
    SELECT @var3 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CurriculumTemplateItemHours]') AND [c].[name] = N'MethodNotes');
    IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [CurriculumTemplateItemHours] DROP CONSTRAINT ' + @var3 + ';');
    ALTER TABLE [CurriculumTemplateItemHours] DROP COLUMN [MethodNotes];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    DECLARE @var4 nvarchar(max);
    SELECT @var4 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CurriculumTemplateItemHours]') AND [c].[name] = N'Notes');
    IF @var4 IS NOT NULL EXEC(N'ALTER TABLE [CurriculumTemplateItemHours] DROP CONSTRAINT ' + @var4 + ';');
    ALTER TABLE [CurriculumTemplateItemHours] DROP COLUMN [Notes];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    DECLARE @var5 nvarchar(max);
    SELECT @var5 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CurriculumTemplateItemHours]') AND [c].[name] = N'Requirement');
    IF @var5 IS NOT NULL EXEC(N'ALTER TABLE [CurriculumTemplateItemHours] DROP CONSTRAINT ' + @var5 + ';');
    ALTER TABLE [CurriculumTemplateItemHours] DROP COLUMN [Requirement];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    DECLARE @var6 nvarchar(max);
    SELECT @var6 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CurriculumTemplateItemHours]') AND [c].[name] = N'ValueKind');
    IF @var6 IS NOT NULL EXEC(N'ALTER TABLE [CurriculumTemplateItemHours] DROP CONSTRAINT ' + @var6 + ';');
    ALTER TABLE [CurriculumTemplateItemHours] DROP COLUMN [ValueKind];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    EXEC(N'ALTER TABLE [CurriculumTemplateItemHours] ADD CONSTRAINT [CK_CurriculumTemplateItemHours_Any] CHECK ([WeeklyHours] IS NOT NULL OR [MinWeeklyHours] IS NOT NULL OR [MaxWeeklyHours] IS NOT NULL OR [AnnualHours] IS NOT NULL)');
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor'
)
BEGIN
    DELETE FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor';
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
