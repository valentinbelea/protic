/* =============================================================================
   ROLLBACK etapa 4.1.3 – ATENȚIE: ȘTERGE coloanele SourceContentHash, ContentVerifiedAt și
   ContentVerifiedByUserId din CurriculumTemplates – se pierd amprenta conținutului importat și confirmările
   conținutului (template-urile rămân). ȘTERGE totalurile de referință pe arie și componentă
   (CurriculumTemplateReferenceTotals cu arie și componentă completate, de ex. subtotalurile ariilor din
   planurile OMEC importate), apoi recreează constrângerea CK_CurriculumTemplateReferenceTotals_Scope.
   Template-urile importate, liniile și orele lor nu se șterg.
   Rulați doar dacă trebuie anulată instalarea și după backup.
   Precondiție: rollback-ul 12 (etapa 4.1.3.A–F) a fost rulat mai întâi.
   Readuce baza la migrația 20261217084954_AddCurriculumTemplateEditor.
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

IF EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261217134840_AddCurriculumSourceIssues')
BEGIN
    RAISERROR(N'Rulați mai întâi rollback/12_Rollback_AddCurriculumSourceIssues.sql (migrația 20261217134840_AddCurriculumSourceIssues este încă aplicată).', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125246_AddCurriculumCatalogSync'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CurriculumTemplates]') AND [c].[name] = N'ContentVerifiedAt');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [CurriculumTemplates] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [CurriculumTemplates] DROP COLUMN [ContentVerifiedAt];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125246_AddCurriculumCatalogSync'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CurriculumTemplates]') AND [c].[name] = N'ContentVerifiedByUserId');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [CurriculumTemplates] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [CurriculumTemplates] DROP COLUMN [ContentVerifiedByUserId];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125246_AddCurriculumCatalogSync'
)
BEGIN
    DECLARE @var2 nvarchar(max);
    SELECT @var2 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CurriculumTemplates]') AND [c].[name] = N'SourceContentHash');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [CurriculumTemplates] DROP CONSTRAINT ' + @var2 + ';');
    ALTER TABLE [CurriculumTemplates] DROP COLUMN [SourceContentHash];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125246_AddCurriculumCatalogSync'
)
BEGIN
    DELETE FROM [CurriculumTemplateReferenceTotals] WHERE [CurriculumComponentId] IS NOT NULL AND [CurriculumAreaId] IS NOT NULL;
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125246_AddCurriculumCatalogSync'
)
BEGIN
    EXEC(N'ALTER TABLE [CurriculumTemplateReferenceTotals] ADD CONSTRAINT [CK_CurriculumTemplateReferenceTotals_Scope] CHECK ([CurriculumComponentId] IS NULL OR [CurriculumAreaId] IS NULL)');
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125246_AddCurriculumCatalogSync'
)
BEGIN
    DELETE FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125246_AddCurriculumCatalogSync';
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
