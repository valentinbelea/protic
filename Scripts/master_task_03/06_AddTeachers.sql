/* =============================================================================
   ProTIC – Orar, etapa 2.5: profesori
   Migrația EF: 20261216095006_AddTeachers
   Creează: Teachers (identitatea profesorului, comună instituțiilor; legătura opțională cu un cont de
            utilizator, cel mult o identitate pe cont), TeacherInstitutions (profesorul într-o instituție:
            cod, denumire compactă, culoare, stare), TeacherSubjects (disciplinele pe care le poate preda,
            cel mult una principală activă), TeacherYearSettings (încadrarea, norma și limitele pe an școlar).
   Tabelele pornesc goale (profesorii se adaugă din aplicație).
   Nu modifică și nu șterge tabele sau date existente.

   Precondiție: scriptul 05_AddSubjectsAndActivityTypes.sql a fost rulat (20261215143914_AddSubjectsAndActivityTypes).
   Idempotent și tranzacțional, ca 01–05.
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

IF NOT EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261215143914_AddSubjectsAndActivityTypes')
BEGIN
    RAISERROR(N'Precondiție neîndeplinită: migrația 20261215143914_AddSubjectsAndActivityTypes nu este aplicată. Rulați mai întâi 05_AddSubjectsAndActivityTypes.sql.', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    CREATE TABLE [Teachers] (
        [Id] int NOT NULL IDENTITY,
        [FirstName] nvarchar(100) NOT NULL,
        [LastName] nvarchar(100) NOT NULL,
        [Title] nvarchar(30) NULL,
        [Email] nvarchar(200) NULL,
        [Phone] nvarchar(30) NULL,
        [UserId] int NULL,
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Teachers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Teachers_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    CREATE TABLE [TeacherInstitutions] (
        [Id] int NOT NULL IDENTITY,
        [TeacherId] int NOT NULL,
        [InstitutionId] int NOT NULL,
        [ShortCode] nvarchar(10) NOT NULL,
        [DisplayName] nvarchar(50) NOT NULL,
        [Color] char(7) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [Notes] nvarchar(1000) NULL,
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_TeacherInstitutions] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_TeacherInstitutions_Id_InstitutionId] UNIQUE ([Id], [InstitutionId]),
        CONSTRAINT [CK_TeacherInstitutions_Color] CHECK ([Color] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'),
        CONSTRAINT [FK_TeacherInstitutions_Institutions_InstitutionId] FOREIGN KEY ([InstitutionId]) REFERENCES [Institutions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TeacherInstitutions_Teachers_TeacherId] FOREIGN KEY ([TeacherId]) REFERENCES [Teachers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    CREATE TABLE [TeacherSubjects] (
        [TeacherInstitutionId] int NOT NULL,
        [SubjectId] int NOT NULL,
        [InstitutionId] int NOT NULL,
        [IsPrimary] bit NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        CONSTRAINT [PK_TeacherSubjects] PRIMARY KEY ([TeacherInstitutionId], [SubjectId]),
        CONSTRAINT [CK_TeacherSubjects_PrimaryActive] CHECK ([IsPrimary] = 0 OR [IsActive] = 1),
        CONSTRAINT [FK_TeacherSubjects_Subjects_SubjectId_InstitutionId] FOREIGN KEY ([SubjectId], [InstitutionId]) REFERENCES [Subjects] ([Id], [InstitutionId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TeacherSubjects_TeacherInstitutions_TeacherInstitutionId_InstitutionId] FOREIGN KEY ([TeacherInstitutionId], [InstitutionId]) REFERENCES [TeacherInstitutions] ([Id], [InstitutionId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    CREATE TABLE [TeacherYearSettings] (
        [Id] int NOT NULL IDENTITY,
        [InstitutionId] int NOT NULL,
        [TeacherInstitutionId] int NOT NULL,
        [SchoolYearId] int NOT NULL,
        [EmploymentType] tinyint NULL,
        [TeachingNormHours] decimal(4,1) NULL,
        [MaxWeeklyHours] decimal(4,1) NULL,
        [MinDailyHours] tinyint NULL,
        [MaxDailyHours] tinyint NULL,
        [MaxGapsPerDay] tinyint NULL,
        [MaxGapsPerWeek] tinyint NULL,
        [DesiredFreeDays] tinyint NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [Notes] nvarchar(1000) NULL,
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_TeacherYearSettings] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_TeacherYearSettings_Daily] CHECK (([MinDailyHours] IS NULL OR [MinDailyHours] BETWEEN 1 AND 16) AND ([MaxDailyHours] IS NULL OR [MaxDailyHours] BETWEEN 1 AND 16) AND ([MinDailyHours] IS NULL OR [MaxDailyHours] IS NULL OR [MinDailyHours] <= [MaxDailyHours])),
        CONSTRAINT [CK_TeacherYearSettings_EmploymentType] CHECK ([EmploymentType] IS NULL OR [EmploymentType] BETWEEN 1 AND 5),
        CONSTRAINT [CK_TeacherYearSettings_FreeDays] CHECK ([DesiredFreeDays] IS NULL OR [DesiredFreeDays] <= 6),
        CONSTRAINT [CK_TeacherYearSettings_Gaps] CHECK (([MaxGapsPerDay] IS NULL OR [MaxGapsPerDay] <= 10) AND ([MaxGapsPerWeek] IS NULL OR [MaxGapsPerWeek] <= 50) AND ([MaxGapsPerDay] IS NULL OR [MaxGapsPerWeek] IS NULL OR [MaxGapsPerDay] <= [MaxGapsPerWeek])),
        CONSTRAINT [CK_TeacherYearSettings_MaxWeekly] CHECK ([MaxWeeklyHours] IS NULL OR ([MaxWeeklyHours] > 0 AND [MaxWeeklyHours] <= 80 AND [MaxWeeklyHours] * 2 = FLOOR([MaxWeeklyHours] * 2))),
        CONSTRAINT [CK_TeacherYearSettings_Norm] CHECK ([TeachingNormHours] IS NULL OR ([TeachingNormHours] BETWEEN 0 AND 80 AND [TeachingNormHours] * 2 = FLOOR([TeachingNormHours] * 2))),
        CONSTRAINT [CK_TeacherYearSettings_NormMax] CHECK ([TeachingNormHours] IS NULL OR [MaxWeeklyHours] IS NULL OR [MaxWeeklyHours] >= [TeachingNormHours]),
        CONSTRAINT [FK_TeacherYearSettings_SchoolYears_SchoolYearId_InstitutionId] FOREIGN KEY ([SchoolYearId], [InstitutionId]) REFERENCES [SchoolYears] ([Id], [InstitutionId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TeacherYearSettings_TeacherInstitutions_TeacherInstitutionId_InstitutionId] FOREIGN KEY ([TeacherInstitutionId], [InstitutionId]) REFERENCES [TeacherInstitutions] ([Id], [InstitutionId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TeacherInstitutions_InstitutionId_ShortCode] ON [TeacherInstitutions] ([InstitutionId], [ShortCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TeacherInstitutions_TeacherId_InstitutionId] ON [TeacherInstitutions] ([TeacherId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    CREATE INDEX [IX_Teachers_LastName_FirstName] ON [Teachers] ([LastName], [FirstName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Teachers_UserId] ON [Teachers] ([UserId]) WHERE [UserId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    CREATE INDEX [IX_TeacherSubjects_SubjectId_InstitutionId] ON [TeacherSubjects] ([SubjectId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    CREATE INDEX [IX_TeacherSubjects_TeacherInstitutionId_InstitutionId] ON [TeacherSubjects] ([TeacherInstitutionId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_TeacherSubjects_Primary] ON [TeacherSubjects] ([TeacherInstitutionId]) WHERE [IsPrimary] = 1 AND [IsActive] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    CREATE INDEX [IX_TeacherYearSettings_SchoolYearId_InstitutionId] ON [TeacherYearSettings] ([SchoolYearId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    CREATE INDEX [IX_TeacherYearSettings_TeacherInstitutionId_InstitutionId] ON [TeacherYearSettings] ([TeacherInstitutionId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TeacherYearSettings_TeacherInstitutionId_SchoolYearId] ON [TeacherYearSettings] ([TeacherInstitutionId], [SchoolYearId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216095006_AddTeachers'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261216095006_AddTeachers', N'10.0.5');
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
