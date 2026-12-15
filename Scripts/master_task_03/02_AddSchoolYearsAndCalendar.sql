/* =============================================================================
   ProTIC – Orar, etapa 2.1: ani școlari și calendar școlar
   Migrația EF: 20261214165333_AddSchoolYearsAndCalendar
   Creează: SchoolYears, CalendarPeriods.
   Nu modifică și nu șterge tabele sau date existente.

   Precondiție: scriptul 01_AddInstitutions.sql a fost rulat (20261214162402_AddInstitutions).
   Idempotent și tranzacțional, ca 01.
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

IF NOT EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261214162402_AddInstitutions')
BEGIN
    RAISERROR(N'Precondiție neîndeplinită: migrația 20261214162402_AddInstitutions nu este aplicată. Rulați mai întâi 01_AddInstitutions.sql.', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214165333_AddSchoolYearsAndCalendar'
)
BEGIN
    CREATE TABLE [SchoolYears] (
        [Id] int NOT NULL IDENTITY,
        [InstitutionId] int NOT NULL,
        [Name] nvarchar(20) NOT NULL,
        [StartDate] date NOT NULL,
        [EndDate] date NOT NULL,
        [IsCurrent] bit NOT NULL,
        [WorkingDaysMask] tinyint NOT NULL DEFAULT CAST(31 AS tinyint),
        [WeekMode] tinyint NOT NULL DEFAULT CAST(0 AS tinyint),
        [WeekAReferenceDate] date NULL,
        [Status] tinyint NOT NULL DEFAULT CAST(0 AS tinyint),
        [CopiedFromSchoolYearId] int NULL,
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SchoolYears] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_SchoolYears_Id_InstitutionId] UNIQUE ([Id], [InstitutionId]),
        CONSTRAINT [CK_SchoolYears_ClosedNotCurrent] CHECK (NOT ([IsCurrent] = 1 AND [Status] = 2)),
        CONSTRAINT [CK_SchoolYears_CopiedFrom] CHECK ([CopiedFromSchoolYearId] IS NULL OR [CopiedFromSchoolYearId] <> [Id]),
        CONSTRAINT [CK_SchoolYears_Dates] CHECK ([EndDate] > [StartDate]),
        CONSTRAINT [CK_SchoolYears_Status] CHECK ([Status] IN (0, 1, 2)),
        CONSTRAINT [CK_SchoolYears_WeekMode] CHECK ([WeekMode] = 0 OR ([WeekMode] = 1 AND [WeekAReferenceDate] IS NOT NULL)),
        CONSTRAINT [CK_SchoolYears_WorkingDays] CHECK ([WorkingDaysMask] BETWEEN 1 AND 127),
        CONSTRAINT [FK_SchoolYears_Institutions_InstitutionId] FOREIGN KEY ([InstitutionId]) REFERENCES [Institutions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SchoolYears_SchoolYears_CopiedFromSchoolYearId] FOREIGN KEY ([CopiedFromSchoolYearId]) REFERENCES [SchoolYears] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214165333_AddSchoolYearsAndCalendar'
)
BEGIN
    CREATE TABLE [CalendarPeriods] (
        [Id] int NOT NULL IDENTITY,
        [InstitutionId] int NOT NULL,
        [SchoolYearId] int NOT NULL,
        [Type] tinyint NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [StartDate] date NOT NULL,
        [EndDate] date NOT NULL,
        [HasRegularClasses] bit NOT NULL,
        [ActsAsDayOfWeek] tinyint NULL,
        [Notes] nvarchar(1000) NULL,
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_CalendarPeriods] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CalendarPeriods_Dates] CHECK ([EndDate] >= [StartDate]),
        CONSTRAINT [CK_CalendarPeriods_NoClasses] CHECK ([Type] NOT IN (2, 3, 10) OR [HasRegularClasses] = 0),
        CONSTRAINT [CK_CalendarPeriods_Recovery] CHECK (([Type] = 8 AND [ActsAsDayOfWeek] BETWEEN 1 AND 7 AND [HasRegularClasses] = 1 AND [StartDate] = [EndDate]) OR ([Type] <> 8 AND [ActsAsDayOfWeek] IS NULL)),
        CONSTRAINT [CK_CalendarPeriods_Type] CHECK ([Type] BETWEEN 1 AND 10),
        CONSTRAINT [FK_CalendarPeriods_SchoolYears_SchoolYearId_InstitutionId] FOREIGN KEY ([SchoolYearId], [InstitutionId]) REFERENCES [SchoolYears] ([Id], [InstitutionId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214165333_AddSchoolYearsAndCalendar'
)
BEGIN
    CREATE INDEX [IX_CalendarPeriods_SchoolYearId_InstitutionId] ON [CalendarPeriods] ([SchoolYearId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214165333_AddSchoolYearsAndCalendar'
)
BEGIN
    CREATE INDEX [IX_CalendarPeriods_SchoolYearId_StartDate] ON [CalendarPeriods] ([SchoolYearId], [StartDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214165333_AddSchoolYearsAndCalendar'
)
BEGIN
    CREATE INDEX [IX_SchoolYears_CopiedFromSchoolYearId] ON [SchoolYears] ([CopiedFromSchoolYearId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214165333_AddSchoolYearsAndCalendar'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SchoolYears_InstitutionId_Name] ON [SchoolYears] ([InstitutionId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214165333_AddSchoolYearsAndCalendar'
)
BEGIN
    CREATE INDEX [IX_SchoolYears_InstitutionId_StartDate] ON [SchoolYears] ([InstitutionId], [StartDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214165333_AddSchoolYearsAndCalendar'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_SchoolYears_InstitutionId_Current] ON [SchoolYears] ([InstitutionId]) WHERE [IsCurrent] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214165333_AddSchoolYearsAndCalendar'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261214165333_AddSchoolYearsAndCalendar', N'10.0.5');
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
