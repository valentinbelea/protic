/* =============================================================================
   ROLLBACK etapa 4.1.1 – ATENȚIE: ȘTERGE tabelele StandardNomenclatureItems, CurriculumComponents,
   CurriculumAreas, CurriculumTemplates, CurriculumTemplateGrades, CurriculumTemplateItems și
   CurriculumTemplateItemHours cu toate datele lor (template-urile globale și ale instituțiilor, cu toate
   versiunile, clasele, liniile și orele; componentele și ariile curriculare proprii și de sistem;
   identificatorii standard). Elimină și coloana StandardItemId din EducationCycles, EducationTracks,
   Profiles, Specializations, StudyRegimes și Subjects – se pierd asocierile cu identificatorii standard
   (rândurile din aceste tabele nu se șterg).
   Rulați doar dacă trebuie anulată instalarea și după backup.
   Precondiție: rollback-ul etapei 4.1.2 a fost rulat mai întâi.
   Readuce baza la migrația 20261216125956_AddStudentClassesAndGroups.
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

IF EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261217084954_AddCurriculumTemplateEditor')
BEGIN
    RAISERROR(N'Rulați mai întâi rollback/10_Rollback_AddCurriculumTemplateEditor.sql (migrația 20261217084954_AddCurriculumTemplateEditor este încă aplicată).', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [EducationCycles] DROP CONSTRAINT [FK_EducationCycles_StandardNomenclatureItems_StandardItemId];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [EducationTracks] DROP CONSTRAINT [FK_EducationTracks_StandardNomenclatureItems_StandardItemId];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [Profiles] DROP CONSTRAINT [FK_Profiles_StandardNomenclatureItems_StandardItemId];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [Specializations] DROP CONSTRAINT [FK_Specializations_StandardNomenclatureItems_StandardItemId];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [StudyRegimes] DROP CONSTRAINT [FK_StudyRegimes_StandardNomenclatureItems_StandardItemId];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    ALTER TABLE [Subjects] DROP CONSTRAINT [FK_Subjects_StandardNomenclatureItems_StandardItemId];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP TABLE [CurriculumTemplateItemHours];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP TABLE [CurriculumTemplateGrades];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP TABLE [CurriculumTemplateItems];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP TABLE [CurriculumAreas];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP TABLE [CurriculumComponents];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP TABLE [CurriculumTemplates];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP TABLE [StandardNomenclatureItems];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP INDEX [IX_Subjects_StandardItemId] ON [Subjects];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP INDEX [UX_Subjects_StandardItem] ON [Subjects];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP INDEX [IX_StudyRegimes_StandardItemId] ON [StudyRegimes];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP INDEX [UX_StudyRegimes_StandardItem] ON [StudyRegimes];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP INDEX [IX_Specializations_StandardItemId] ON [Specializations];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP INDEX [UX_Specializations_StandardItem] ON [Specializations];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP INDEX [IX_Profiles_StandardItemId] ON [Profiles];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP INDEX [UX_Profiles_StandardItem] ON [Profiles];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP INDEX [IX_EducationTracks_StandardItemId] ON [EducationTracks];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP INDEX [UX_EducationTracks_StandardItem] ON [EducationTracks];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP INDEX [IX_EducationCycles_StandardItemId] ON [EducationCycles];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DROP INDEX [UX_EducationCycles_StandardItem] ON [EducationCycles];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Subjects]') AND [c].[name] = N'StandardItemId');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [Subjects] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [Subjects] DROP COLUMN [StandardItemId];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StudyRegimes]') AND [c].[name] = N'StandardItemId');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [StudyRegimes] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [StudyRegimes] DROP COLUMN [StandardItemId];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DECLARE @var2 nvarchar(max);
    SELECT @var2 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Specializations]') AND [c].[name] = N'StandardItemId');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [Specializations] DROP CONSTRAINT ' + @var2 + ';');
    ALTER TABLE [Specializations] DROP COLUMN [StandardItemId];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DECLARE @var3 nvarchar(max);
    SELECT @var3 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Profiles]') AND [c].[name] = N'StandardItemId');
    IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [Profiles] DROP CONSTRAINT ' + @var3 + ';');
    ALTER TABLE [Profiles] DROP COLUMN [StandardItemId];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DECLARE @var4 nvarchar(max);
    SELECT @var4 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[EducationTracks]') AND [c].[name] = N'StandardItemId');
    IF @var4 IS NOT NULL EXEC(N'ALTER TABLE [EducationTracks] DROP CONSTRAINT ' + @var4 + ';');
    ALTER TABLE [EducationTracks] DROP COLUMN [StandardItemId];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DECLARE @var5 nvarchar(max);
    SELECT @var5 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[EducationCycles]') AND [c].[name] = N'StandardItemId');
    IF @var5 IS NOT NULL EXEC(N'ALTER TABLE [EducationCycles] DROP CONSTRAINT ' + @var5 + ';');
    ALTER TABLE [EducationCycles] DROP COLUMN [StandardItemId];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates'
)
BEGIN
    DELETE FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216145726_AddCurriculumTemplates';
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
