/* =============================================================================
   ROLLBACK etapa 4.1.3.A–F – ATENȚIE: ȘTERGE coloana SourceIssues din CurriculumTemplates (se pierd
   problemele deschise ale surselor: template-urile importate din fișiere neverificate ar putea fi apoi
   confirmate și publicate – sincronizați din nou după reaplicare) și coloana TeacherGroupCode din
   CurriculumTemplateItems (se pierde gruparea rândurilor pe cadrul didactic, de ex. „INV” la primar).
   Template-urile, liniile și orele lor nu se șterg.
   Rulați doar dacă trebuie anulată instalarea și după backup.
   Readuce baza la migrația 20261217125246_AddCurriculumCatalogSync.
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

BEGIN TRANSACTION;
IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217134840_AddCurriculumSourceIssues'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CurriculumTemplates]') AND [c].[name] = N'SourceIssues');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [CurriculumTemplates] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [CurriculumTemplates] DROP COLUMN [SourceIssues];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217134840_AddCurriculumSourceIssues'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[CurriculumTemplateItems]') AND [c].[name] = N'TeacherGroupCode');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [CurriculumTemplateItems] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [CurriculumTemplateItems] DROP COLUMN [TeacherGroupCode];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217134840_AddCurriculumSourceIssues'
)
BEGIN
    DELETE FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217134840_AddCurriculumSourceIssues';
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
