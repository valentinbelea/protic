/* =============================================================================
   ProTIC – Orar, etapa 1: instituții, solicitări de înregistrare, roluri pe instituție
   Migrația EF: 20261214162402_AddInstitutions
   Creează: Institutions, InstitutionRequests, InstitutionRoles (+ 6 roluri),
            UserInstitutions, UserInstitutionRoles.
   Nu modifică și nu șterge tabele sau date existente.

   Precondiție: baza este la migrația 20260326075724_AddQuizSubmissions
   (pe o bază fără __EFMigrationsHistory rulați mai întâi 00_BaselineMigrationsHistory.sql).
   Idempotent: poate fi rulat de mai multe ori (pașii deja aplicați sunt săriți).
   Tranzacțional: la orice eroare nu rămâne nimic aplicat.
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

IF NOT EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20260326075724_AddQuizSubmissions')
BEGIN
    RAISERROR(N'Precondiție neîndeplinită: migrația 20260326075724_AddQuizSubmissions nu este aplicată. Scriptul a fost oprit.', 16, 1);
    SET NOEXEC ON;   -- nu se mai execută nimic din script
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    CREATE TABLE [InstitutionRoles] (
        [Id] int NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_InstitutionRoles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    CREATE TABLE [Institutions] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(200) NOT NULL,
        [ShortName] nvarchar(50) NULL,
        [Code] nvarchar(30) NOT NULL,
        [FiscalCode] nvarchar(20) NULL,
        [Address] nvarchar(250) NOT NULL,
        [City] nvarchar(100) NOT NULL,
        [County] nvarchar(100) NOT NULL,
        [Email] nvarchar(150) NULL,
        [Phone] nvarchar(30) NULL,
        [Website] nvarchar(200) NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        CONSTRAINT [PK_Institutions] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    CREATE TABLE [InstitutionRequests] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(200) NOT NULL,
        [ShortName] nvarchar(50) NULL,
        [Code] nvarchar(30) NOT NULL,
        [FiscalCode] nvarchar(20) NULL,
        [Address] nvarchar(250) NOT NULL,
        [City] nvarchar(100) NOT NULL,
        [County] nvarchar(100) NOT NULL,
        [Email] nvarchar(150) NULL,
        [Phone] nvarchar(30) NULL,
        [Website] nvarchar(200) NULL,
        [RequestedByUserId] int NOT NULL,
        [RequestedAt] datetime2(0) NOT NULL,
        [UpdatedAt] datetime2(0) NULL,
        [Status] tinyint NOT NULL,
        [ReviewedByUserId] int NULL,
        [ReviewedAt] datetime2(0) NULL,
        [ReviewNotes] nvarchar(1000) NULL,
        [InstitutionId] int NULL,
        [PreviousRequestId] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_InstitutionRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_InstitutionRequests_ApprovedHasInstitution] CHECK ([Status] <> 1 OR [InstitutionId] IS NOT NULL),
        CONSTRAINT [CK_InstitutionRequests_RejectedHasNotes] CHECK ([Status] <> 2 OR LEN(LTRIM(RTRIM([ReviewNotes]))) > 0),
        CONSTRAINT [CK_InstitutionRequests_Status] CHECK ([Status] IN (0, 1, 2, 3)),
        CONSTRAINT [FK_InstitutionRequests_InstitutionRequests_PreviousRequestId] FOREIGN KEY ([PreviousRequestId]) REFERENCES [InstitutionRequests] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_InstitutionRequests_Institutions_InstitutionId] FOREIGN KEY ([InstitutionId]) REFERENCES [Institutions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_InstitutionRequests_Users_RequestedByUserId] FOREIGN KEY ([RequestedByUserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    CREATE TABLE [UserInstitutions] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [InstitutionId] int NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [IsDefault] bit NOT NULL,
        [CreatedAt] datetime2(0) NOT NULL,
        [CreatedByUserId] int NULL,
        [UpdatedAt] datetime2(0) NULL,
        [UpdatedByUserId] int NULL,
        CONSTRAINT [PK_UserInstitutions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_UserInstitutions_Institutions_InstitutionId] FOREIGN KEY ([InstitutionId]) REFERENCES [Institutions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_UserInstitutions_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    CREATE TABLE [UserInstitutionRoles] (
        [UserInstitutionId] int NOT NULL,
        [InstitutionRoleId] int NOT NULL,
        [AssignedAt] datetime2(0) NOT NULL,
        [AssignedByUserId] int NULL,
        CONSTRAINT [PK_UserInstitutionRoles] PRIMARY KEY ([UserInstitutionId], [InstitutionRoleId]),
        CONSTRAINT [FK_UserInstitutionRoles_InstitutionRoles_InstitutionRoleId] FOREIGN KEY ([InstitutionRoleId]) REFERENCES [InstitutionRoles] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_UserInstitutionRoles_UserInstitutions_UserInstitutionId] FOREIGN KEY ([UserInstitutionId]) REFERENCES [UserInstitutions] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Name', N'SortOrder') AND [object_id] = OBJECT_ID(N'[InstitutionRoles]'))
        SET IDENTITY_INSERT [InstitutionRoles] ON;
    EXEC(N'INSERT INTO [InstitutionRoles] ([Id], [Code], [Name], [SortOrder])
    VALUES (1, N''InstitutionAdmin'', N''Institution administrator'', 1),
    (2, N''TimetableManager'', N''Timetable manager'', 2),
    (3, N''Director'', N''Director'', 3),
    (4, N''Secretariat'', N''Secretariat'', 4),
    (5, N''Teacher'', N''Teacher'', 5),
    (6, N''Viewer'', N''Viewer'', 6)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Name', N'SortOrder') AND [object_id] = OBJECT_ID(N'[InstitutionRoles]'))
        SET IDENTITY_INSERT [InstitutionRoles] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_InstitutionRequests_InstitutionId] ON [InstitutionRequests] ([InstitutionId]) WHERE [InstitutionId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    CREATE INDEX [IX_InstitutionRequests_PreviousRequestId] ON [InstitutionRequests] ([PreviousRequestId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    CREATE INDEX [IX_InstitutionRequests_RequestedByUserId] ON [InstitutionRequests] ([RequestedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    CREATE INDEX [IX_InstitutionRequests_Status_RequestedAt] ON [InstitutionRequests] ([Status], [RequestedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    CREATE UNIQUE INDEX [IX_InstitutionRoles_Code] ON [InstitutionRoles] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Institutions_Code] ON [Institutions] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    CREATE INDEX [IX_Institutions_Name] ON [Institutions] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    CREATE INDEX [IX_UserInstitutionRoles_InstitutionRoleId] ON [UserInstitutionRoles] ([InstitutionRoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    CREATE INDEX [IX_UserInstitutions_InstitutionId] ON [UserInstitutions] ([InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    CREATE UNIQUE INDEX [IX_UserInstitutions_UserId_InstitutionId] ON [UserInstitutions] ([UserId], [InstitutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_UserInstitutions_UserId_Default] ON [UserInstitutions] ([UserId]) WHERE [IsDefault] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214162402_AddInstitutions'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261214162402_AddInstitutions', N'10.0.5');
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
