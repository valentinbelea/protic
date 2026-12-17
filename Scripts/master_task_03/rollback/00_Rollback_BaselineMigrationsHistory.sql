/* =============================================================================
   ROLLBACK baseline – ATENȚIE: ȘTERGE tabela __EFMigrationsHistory (evidența migrațiilor).
   Nu atinge alte tabele sau date. Readuce baza la starea dinaintea scriptului 00.
   Precondiție: rollback-urile 12, 11, 10, 09, 08, 07, 06, 05, 04, 03, 02 și 01 au fost rulate (în tabelă există doar migrațiile de bază).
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
    PRINT N'Tabela __EFMigrationsHistory nu există. Nu se modifică nimic.';
    SET NOEXEC ON;
END;
GO
IF EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] NOT IN (N'20260325100554_InitialCreate', N'20260325111840_AddDocumentDescription', N'20260325113942_AddDocumentOrder', N'20260325130659_AddDocumentContent', N'20260326072528_AddQuizzes', N'20260326075724_AddQuizSubmissions'))
BEGIN
    RAISERROR(N'Există migrații aplicate după cele de bază. Rulați mai întâi rollback-urile 12, 11, 10, 09, 08, 07, 06, 05, 04, 03, 02 și 01.', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
    DROP TABLE [dbo].[__EFMigrationsHistory];
COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
