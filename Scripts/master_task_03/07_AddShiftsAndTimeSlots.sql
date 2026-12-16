/* =============================================================================
   ProTIC – Orar, etapa 3.1: schimburi și intervale orare
   Migrația EF: 20261216111405_AddShiftsAndTimeSlots
   Creează: Shifts (schimburile anului școlar: cod, denumire, ora de început, durata orei și a pauzei,
            numărul de ore, culoare, stare), ShiftBreaks (pauzele speciale: după ce oră și cât durează),
            TimeSlots (intervalele orare: programul standard, cu DayOfWeek NULL, și programele
            particularizate pe zile, 1 = luni … 7 = duminică; marcajul „modificat manual”),
            ShiftGradeLevels (schimbul implicit al fiecărui nivel de studiu, cel mult unul pe an).
   Tabelele pornesc goale (schimburile se adaugă din aplicație sau se preiau din anul anterior).
   Nu modifică și nu șterge tabele sau date existente.

   Precondiție: scriptul 06_AddTeachers.sql a fost rulat (20261216095006_AddTeachers).
   Idempotent și tranzacțional, ca 01–06.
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

IF NOT EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261216095006_AddTeachers')
BEGIN
    RAISERROR(N'Precondiție neîndeplinită: migrația 20261216095006_AddTeachers nu este aplicată. Rulați mai întâi 06_AddTeachers.sql.', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    CREATE TABLE [Shifts] (
        [Id] int NOT NULL IDENTITY,
        [InstitutionId] int NOT NULL,
        [SchoolYearId] int NOT NULL,
        [Code] nvarchar(10) NOT NULL,
        [Name] nvarchar(50) NOT NULL,
        [StartTime] time(0) NOT NULL,
        [LessonDurationMinutes] tinyint NOT NULL,
        [BreakDurationMinutes] tinyint NOT NULL,
        [MaxLessonsPerDay] tinyint NOT NULL,
        [Color] char(7) NOT NULL,
        [DisplayOrder] int NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [Notes] nvarchar(500) NULL,
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Shifts] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_Shifts_Id_InstitutionId] UNIQUE ([Id], [InstitutionId]),
        CONSTRAINT [AK_Shifts_Id_SchoolYearId_InstitutionId] UNIQUE ([Id], [SchoolYearId], [InstitutionId]),
        CONSTRAINT [CK_Shifts_BreakDuration] CHECK ([BreakDurationMinutes] <= 180),
        CONSTRAINT [CK_Shifts_Color] CHECK ([Color] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'),
        CONSTRAINT [CK_Shifts_DisplayOrder] CHECK ([DisplayOrder] BETWEEN 0 AND 9999),
        CONSTRAINT [CK_Shifts_LessonDuration] CHECK ([LessonDurationMinutes] BETWEEN 1 AND 180),
        CONSTRAINT [CK_Shifts_MaxLessons] CHECK ([MaxLessonsPerDay] BETWEEN 1 AND 14),
        CONSTRAINT [FK_Shifts_SchoolYears_SchoolYearId_InstitutionId] FOREIGN KEY ([SchoolYearId], [InstitutionId]) REFERENCES [SchoolYears] ([Id], [InstitutionId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    CREATE TABLE [ShiftBreaks] (
        [Id] int NOT NULL IDENTITY,
        [InstitutionId] int NOT NULL,
        [ShiftId] int NOT NULL,
        [AfterLessonNo] tinyint NOT NULL,
        [DurationMinutes] tinyint NOT NULL,
        [Name] nvarchar(50) NULL,
        CONSTRAINT [PK_ShiftBreaks] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ShiftBreaks_AfterLessonNo] CHECK ([AfterLessonNo] BETWEEN 1 AND 13),
        CONSTRAINT [CK_ShiftBreaks_Duration] CHECK ([DurationMinutes] <= 180),
        CONSTRAINT [FK_ShiftBreaks_Shifts_ShiftId_InstitutionId] FOREIGN KEY ([ShiftId], [InstitutionId]) REFERENCES [Shifts] ([Id], [InstitutionId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    CREATE TABLE [ShiftGradeLevels] (
        [ShiftId] int NOT NULL,
        [GradeLevelId] int NOT NULL,
        [SchoolYearId] int NOT NULL,
        [InstitutionId] int NOT NULL,
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        CONSTRAINT [PK_ShiftGradeLevels] PRIMARY KEY ([ShiftId], [GradeLevelId]),
        CONSTRAINT [FK_ShiftGradeLevels_GradeLevels_GradeLevelId_InstitutionId] FOREIGN KEY ([GradeLevelId], [InstitutionId]) REFERENCES [GradeLevels] ([Id], [InstitutionId]) ON DELETE CASCADE,
        CONSTRAINT [FK_ShiftGradeLevels_Shifts_ShiftId_SchoolYearId_InstitutionId] FOREIGN KEY ([ShiftId], [SchoolYearId], [InstitutionId]) REFERENCES [Shifts] ([Id], [SchoolYearId], [InstitutionId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    CREATE TABLE [TimeSlots] (
        [Id] int NOT NULL IDENTITY,
        [InstitutionId] int NOT NULL,
        [ShiftId] int NOT NULL,
        [DayOfWeek] tinyint NULL,
        [LessonNo] tinyint NOT NULL,
        [StartTime] time(0) NOT NULL,
        [EndTime] time(0) NOT NULL,
        [IsManuallyEdited] bit NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        CONSTRAINT [PK_TimeSlots] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_TimeSlots_DayOfWeek] CHECK ([DayOfWeek] IS NULL OR [DayOfWeek] BETWEEN 1 AND 7),
        CONSTRAINT [CK_TimeSlots_LessonNo] CHECK ([LessonNo] BETWEEN 1 AND 14),
        CONSTRAINT [CK_TimeSlots_Times] CHECK ([EndTime] > [StartTime]),
        CONSTRAINT [FK_TimeSlots_Shifts_ShiftId_InstitutionId] FOREIGN KEY ([ShiftId], [InstitutionId]) REFERENCES [Shifts] ([Id], [InstitutionId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ShiftBreaks_ShiftId_AfterLessonNo] ON [ShiftBreaks] ([ShiftId], [AfterLessonNo]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    CREATE INDEX [IX_ShiftBreaks_ShiftId_InstitutionId] ON [ShiftBreaks] ([ShiftId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    CREATE INDEX [IX_ShiftGradeLevels_GradeLevelId_InstitutionId] ON [ShiftGradeLevels] ([GradeLevelId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    CREATE INDEX [IX_ShiftGradeLevels_ShiftId_SchoolYearId_InstitutionId] ON [ShiftGradeLevels] ([ShiftId], [SchoolYearId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    CREATE UNIQUE INDEX [UX_ShiftGradeLevels_Year_Level] ON [ShiftGradeLevels] ([SchoolYearId], [GradeLevelId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Shifts_SchoolYearId_Code] ON [Shifts] ([SchoolYearId], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    CREATE INDEX [IX_Shifts_SchoolYearId_InstitutionId] ON [Shifts] ([SchoolYearId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Shifts_SchoolYearId_Name] ON [Shifts] ([SchoolYearId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    CREATE INDEX [IX_TimeSlots_ShiftId_InstitutionId] ON [TimeSlots] ([ShiftId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    CREATE UNIQUE INDEX [UX_TimeSlots_Shift_Day_Lesson] ON [TimeSlots] ([ShiftId], [DayOfWeek], [LessonNo]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261216111405_AddShiftsAndTimeSlots', N'10.0.5');
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
