/* =============================================================================
   ProTIC – Orar, etapa 3.2: clase și grupe de elevi
   Migrația EF: 20261216125956_AddStudentClassesAndGroups
   Creează: StudentClasses (clasele anului școlar: nivel, sufix, denumire, specializare, regim de studiu,
            disciplina de intensiv, limba de predare, număr de elevi, schimb moștenit sau personalizat,
            sala de bază, diriginte, legătura cu clasa din anul anterior), StudentGroupSets (seturile de
            grupe ale clasei), StudentGroups (grupele, doar cu numărul de elevi; disciplina proprie
            opțională), StudentGroupSetSubjects (disciplinele / tipurile de activitate ale setului).
   Modifică: Rooms – adaugă constrângerea unică AK_Rooms_Id_InstitutionId (Id, InstitutionId), ținta
            cheii străine compuse a sălii de bază. Id este deja cheie primară, deci constrângerea nu
            poate eșua pe datele existente; datele din Rooms nu se modifică.
   Tabelele noi pornesc goale (clasele se adaugă, se generează sau se preiau din aplicație).
   Nu șterge tabele sau date existente.

   Precondiție: scriptul 07_AddShiftsAndTimeSlots.sql a fost rulat (20261216111405_AddShiftsAndTimeSlots).
   Idempotent și tranzacțional, ca 01–07.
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

IF NOT EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261216111405_AddShiftsAndTimeSlots')
BEGIN
    RAISERROR(N'Precondiție neîndeplinită: migrația 20261216111405_AddShiftsAndTimeSlots nu este aplicată. Rulați mai întâi 07_AddShiftsAndTimeSlots.sql.', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    ALTER TABLE [Rooms] ADD CONSTRAINT [AK_Rooms_Id_InstitutionId] UNIQUE ([Id], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE TABLE [StudentClasses] (
        [Id] int NOT NULL IDENTITY,
        [InstitutionId] int NOT NULL,
        [SchoolYearId] int NOT NULL,
        [GradeLevelId] int NOT NULL,
        [Suffix] nvarchar(10) NOT NULL,
        [DisplayName] nvarchar(30) NOT NULL,
        [SpecializationId] int NULL,
        [StudyRegimeId] int NULL,
        [IntensiveSubjectId] int NULL,
        [TeachingLanguage] nvarchar(50) NULL,
        [StudentCount] smallint NOT NULL,
        [ShiftId] int NOT NULL,
        [IsShiftInherited] bit NOT NULL DEFAULT CAST(1 AS bit),
        [HomeRoomId] int NULL,
        [FormTeacherInstitutionId] int NULL,
        [PreviousYearClassId] int NULL,
        [Color] char(7) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [Notes] nvarchar(500) NULL,
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_StudentClasses] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_StudentClasses_Id_InstitutionId] UNIQUE ([Id], [InstitutionId]),
        CONSTRAINT [CK_StudentClasses_Color] CHECK ([Color] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'),
        CONSTRAINT [CK_StudentClasses_StudentCount] CHECK ([StudentCount] BETWEEN 0 AND 999),
        CONSTRAINT [CK_StudentClasses_Suffix] CHECK (LEN([Suffix]) > 0),
        CONSTRAINT [FK_StudentClasses_GradeLevels_GradeLevelId_InstitutionId] FOREIGN KEY ([GradeLevelId], [InstitutionId]) REFERENCES [GradeLevels] ([Id], [InstitutionId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentClasses_Rooms_HomeRoomId_InstitutionId] FOREIGN KEY ([HomeRoomId], [InstitutionId]) REFERENCES [Rooms] ([Id], [InstitutionId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentClasses_SchoolYears_SchoolYearId_InstitutionId] FOREIGN KEY ([SchoolYearId], [InstitutionId]) REFERENCES [SchoolYears] ([Id], [InstitutionId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentClasses_Shifts_ShiftId_SchoolYearId_InstitutionId] FOREIGN KEY ([ShiftId], [SchoolYearId], [InstitutionId]) REFERENCES [Shifts] ([Id], [SchoolYearId], [InstitutionId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentClasses_Specializations_SpecializationId_InstitutionId] FOREIGN KEY ([SpecializationId], [InstitutionId]) REFERENCES [Specializations] ([Id], [InstitutionId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentClasses_StudentClasses_PreviousYearClassId_InstitutionId] FOREIGN KEY ([PreviousYearClassId], [InstitutionId]) REFERENCES [StudentClasses] ([Id], [InstitutionId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentClasses_StudyRegimes_StudyRegimeId_InstitutionId] FOREIGN KEY ([StudyRegimeId], [InstitutionId]) REFERENCES [StudyRegimes] ([Id], [InstitutionId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentClasses_Subjects_IntensiveSubjectId_InstitutionId] FOREIGN KEY ([IntensiveSubjectId], [InstitutionId]) REFERENCES [Subjects] ([Id], [InstitutionId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentClasses_TeacherInstitutions_FormTeacherInstitutionId_InstitutionId] FOREIGN KEY ([FormTeacherInstitutionId], [InstitutionId]) REFERENCES [TeacherInstitutions] ([Id], [InstitutionId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE TABLE [StudentGroupSets] (
        [Id] int NOT NULL IDENTITY,
        [InstitutionId] int NOT NULL,
        [StudentClassId] int NOT NULL,
        [Name] nvarchar(50) NOT NULL,
        [Description] nvarchar(500) NULL,
        [CoversWholeClass] bit NOT NULL DEFAULT CAST(1 AS bit),
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_StudentGroupSets] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_StudentGroupSets_Id_InstitutionId] UNIQUE ([Id], [InstitutionId]),
        CONSTRAINT [AK_StudentGroupSets_Id_StudentClassId_InstitutionId] UNIQUE ([Id], [StudentClassId], [InstitutionId]),
        CONSTRAINT [FK_StudentGroupSets_StudentClasses_StudentClassId_InstitutionId] FOREIGN KEY ([StudentClassId], [InstitutionId]) REFERENCES [StudentClasses] ([Id], [InstitutionId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE TABLE [StudentGroups] (
        [Id] int NOT NULL IDENTITY,
        [InstitutionId] int NOT NULL,
        [StudentGroupSetId] int NOT NULL,
        [StudentClassId] int NOT NULL,
        [Code] nvarchar(10) NOT NULL,
        [Name] nvarchar(50) NOT NULL,
        [StudentCount] smallint NOT NULL,
        [SubjectId] int NULL,
        [Color] char(7) NOT NULL,
        [DisplayOrder] int NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_StudentGroups] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_StudentGroups_Id_StudentClassId] UNIQUE ([Id], [StudentClassId]),
        CONSTRAINT [CK_StudentGroups_Color] CHECK ([Color] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'),
        CONSTRAINT [CK_StudentGroups_DisplayOrder] CHECK ([DisplayOrder] BETWEEN 0 AND 9999),
        CONSTRAINT [CK_StudentGroups_StudentCount] CHECK ([StudentCount] BETWEEN 0 AND 999),
        CONSTRAINT [FK_StudentGroups_StudentGroupSets_StudentGroupSetId_StudentClassId_InstitutionId] FOREIGN KEY ([StudentGroupSetId], [StudentClassId], [InstitutionId]) REFERENCES [StudentGroupSets] ([Id], [StudentClassId], [InstitutionId]) ON DELETE CASCADE,
        CONSTRAINT [FK_StudentGroups_Subjects_SubjectId_InstitutionId] FOREIGN KEY ([SubjectId], [InstitutionId]) REFERENCES [Subjects] ([Id], [InstitutionId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE TABLE [StudentGroupSetSubjects] (
        [Id] int NOT NULL IDENTITY,
        [InstitutionId] int NOT NULL,
        [StudentGroupSetId] int NOT NULL,
        [SubjectId] int NOT NULL,
        [ActivityTypeId] int NULL,
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        CONSTRAINT [PK_StudentGroupSetSubjects] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StudentGroupSetSubjects_ActivityTypes_ActivityTypeId] FOREIGN KEY ([ActivityTypeId]) REFERENCES [ActivityTypes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentGroupSetSubjects_StudentGroupSets_StudentGroupSetId_InstitutionId] FOREIGN KEY ([StudentGroupSetId], [InstitutionId]) REFERENCES [StudentGroupSets] ([Id], [InstitutionId]) ON DELETE CASCADE,
        CONSTRAINT [FK_StudentGroupSetSubjects_SubjectActivityTypes_SubjectId_ActivityTypeId] FOREIGN KEY ([SubjectId], [ActivityTypeId]) REFERENCES [SubjectActivityTypes] ([SubjectId], [ActivityTypeId]) ON DELETE CASCADE,
        CONSTRAINT [FK_StudentGroupSetSubjects_Subjects_SubjectId_InstitutionId] FOREIGN KEY ([SubjectId], [InstitutionId]) REFERENCES [Subjects] ([Id], [InstitutionId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE INDEX [IX_StudentClasses_FormTeacherInstitutionId_InstitutionId] ON [StudentClasses] ([FormTeacherInstitutionId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE INDEX [IX_StudentClasses_GradeLevelId_InstitutionId] ON [StudentClasses] ([GradeLevelId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE INDEX [IX_StudentClasses_HomeRoomId_InstitutionId] ON [StudentClasses] ([HomeRoomId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE INDEX [IX_StudentClasses_IntensiveSubjectId_InstitutionId] ON [StudentClasses] ([IntensiveSubjectId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE INDEX [IX_StudentClasses_PreviousYearClassId_InstitutionId] ON [StudentClasses] ([PreviousYearClassId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StudentClasses_SchoolYearId_GradeLevelId_Suffix] ON [StudentClasses] ([SchoolYearId], [GradeLevelId], [Suffix]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE INDEX [IX_StudentClasses_SchoolYearId_InstitutionId] ON [StudentClasses] ([SchoolYearId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE INDEX [IX_StudentClasses_ShiftId_SchoolYearId_InstitutionId] ON [StudentClasses] ([ShiftId], [SchoolYearId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE INDEX [IX_StudentClasses_SpecializationId_InstitutionId] ON [StudentClasses] ([SpecializationId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE INDEX [IX_StudentClasses_StudyRegimeId_InstitutionId] ON [StudentClasses] ([StudyRegimeId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_StudentClasses_PreviousYearClass] ON [StudentClasses] ([PreviousYearClassId]) WHERE [PreviousYearClassId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StudentGroups_StudentGroupSetId_Code] ON [StudentGroups] ([StudentGroupSetId], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE INDEX [IX_StudentGroups_StudentGroupSetId_StudentClassId_InstitutionId] ON [StudentGroups] ([StudentGroupSetId], [StudentClassId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE INDEX [IX_StudentGroups_SubjectId_InstitutionId] ON [StudentGroups] ([SubjectId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE INDEX [IX_StudentGroupSets_StudentClassId_InstitutionId] ON [StudentGroupSets] ([StudentClassId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StudentGroupSets_StudentClassId_Name] ON [StudentGroupSets] ([StudentClassId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE INDEX [IX_StudentGroupSetSubjects_ActivityTypeId] ON [StudentGroupSetSubjects] ([ActivityTypeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE INDEX [IX_StudentGroupSetSubjects_StudentGroupSetId_InstitutionId] ON [StudentGroupSetSubjects] ([StudentGroupSetId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE INDEX [IX_StudentGroupSetSubjects_SubjectId_ActivityTypeId] ON [StudentGroupSetSubjects] ([SubjectId], [ActivityTypeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE INDEX [IX_StudentGroupSetSubjects_SubjectId_InstitutionId] ON [StudentGroupSetSubjects] ([SubjectId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    CREATE UNIQUE INDEX [UX_StudentGroupSetSubjects_Set_Subject_Activity] ON [StudentGroupSetSubjects] ([StudentGroupSetId], [SubjectId], [ActivityTypeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216125956_AddStudentClassesAndGroups'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261216125956_AddStudentClassesAndGroups', N'10.0.5');
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
