/* =============================================================================
   ProTIC – Orar, etapa 4.1.3.A–F: catalogul național de planuri-cadru predefinite (familii de planuri,
   planuri derivate pentru regimurile intensiv și bilingv, clasa pregătitoare, ore anuale de practică)
   Migrația EF: 20261217134840_AddCurriculumSourceIssues
   Modifică: CurriculumTemplates – adaugă SourceIssues (problemele deschise ale sursei oficiale, câte una pe
            rând, de ex. o anexă înlocuită printr-un ordin al cărui text nu a fost consultat; cât timp este
            completată, conținutul template-ului nu poate fi confirmat și nici publicat; NULL);
            CurriculumTemplateItems – adaugă TeacherGroupCode (grupul de predare al rândului, de ex. „INV”
            pentru disciplinele predate de învățătorul clasei la primar; NULL).
   Planurile-cadru NU sunt populate de acest script: se importă din aplicație
   (Administrare › Planuri-cadru globale › Sincronizează planurile predefinite).
   Nu șterge tabele sau date. Coloanele noi pornesc NULL pentru template-urile existente.

   Precondiție: scriptul 11_AddCurriculumCatalogSync.sql a fost rulat (20261217125246_AddCurriculumCatalogSync).
   Idempotent și tranzacțional, ca 01–11.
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

IF NOT EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261217125246_AddCurriculumCatalogSync')
BEGIN
    RAISERROR(N'Precondiție neîndeplinită: migrația 20261217125246_AddCurriculumCatalogSync nu este aplicată. Rulați mai întâi 11_AddCurriculumCatalogSync.sql.', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217134840_AddCurriculumSourceIssues'
)
BEGIN
    ALTER TABLE [CurriculumTemplates] ADD [SourceIssues] nvarchar(2000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217134840_AddCurriculumSourceIssues'
)
BEGIN
    ALTER TABLE [CurriculumTemplateItems] ADD [TeacherGroupCode] nvarchar(20) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217134840_AddCurriculumSourceIssues'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217134840_AddCurriculumSourceIssues', N'10.0.5');
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
