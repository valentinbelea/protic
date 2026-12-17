/* =============================================================================
   ProTIC – Orar, etapa 4.1.3: sincronizarea catalogului global cu planurile-cadru oficiale (OMEC 4350/2025)
   Migrația EF: 20261217125246_AddCurriculumCatalogSync
   Modifică: CurriculumTemplates – adaugă SourceContentHash (amprenta SHA-256 a conținutului importat din
            fișierul oficial; NULL), ContentVerifiedAt și ContentVerifiedByUserId (confirmarea conținutului
            de către administrator, după verificarea cu documentul oficial; NULL);
            CurriculumTemplateReferenceTotals – elimină constrângerea CK_CurriculumTemplateReferenceTotals_Scope,
            astfel încât un total de referință poate fi și pe arie curriculară și componentă (de ex. subtotalul
            ariei pe TC, CS, CDEOȘ, ca în anexele OMEC).
   Planurile-cadru NU sunt populate de acest script: se importă din aplicație
   (Administrare › Planuri-cadru globale › Sincronizează planurile predefinite).
   Nu șterge tabele sau date. Coloanele noi pornesc NULL pentru template-urile existente.

   Precondiție: scriptul 10_AddCurriculumTemplateEditor.sql a fost rulat (20261217084954_AddCurriculumTemplateEditor).
   Idempotent și tranzacțional, ca 01–10.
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

IF NOT EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor')
BEGIN
    RAISERROR(N'Precondiție neîndeplinită: migrația 20261217084954_AddCurriculumTemplateEditor nu este aplicată. Rulați mai întâi 10_AddCurriculumTemplateEditor.sql.', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125246_AddCurriculumCatalogSync'
)
BEGIN
    ALTER TABLE [CurriculumTemplateReferenceTotals] DROP CONSTRAINT [CK_CurriculumTemplateReferenceTotals_Scope];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125246_AddCurriculumCatalogSync'
)
BEGIN
    ALTER TABLE [CurriculumTemplates] ADD [ContentVerifiedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125246_AddCurriculumCatalogSync'
)
BEGIN
    ALTER TABLE [CurriculumTemplates] ADD [ContentVerifiedByUserId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125246_AddCurriculumCatalogSync'
)
BEGIN
    ALTER TABLE [CurriculumTemplates] ADD [SourceContentHash] char(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125246_AddCurriculumCatalogSync'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217125246_AddCurriculumCatalogSync', N'10.0.5');
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
