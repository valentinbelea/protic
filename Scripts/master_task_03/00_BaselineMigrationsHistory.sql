/* =============================================================================
   ProTIC – înregistrarea stării actuale a bazei de producție (baseline)
   Se rulează O SINGURĂ DATĂ, înaintea scripturilor 01–10, pe o bază creată fără migrații EF
   (fără tabela __EFMigrationsHistory).

   Creează tabela __EFMigrationsHistory (ca EF Core) și înregistrează ca aplicate cele 6 migrații
   existente, de la InitialCreate la 20260326075724_AddQuizSubmissions.
   NU creează, nu modifică și nu șterge alte tabele sau date.

   Verificări înainte de orice modificare (scriptul se oprește dacă una eșuează):
   - toate tabelele și coloanele modelului la 20260326075724_AddQuizSubmissions există, cu tipul, lungimea și
     nulabilitatea așteptate (diferențele sunt listate);
   - Users are cheie primară pe Id (referită de tabelele noi);
   - tabelele etapelor noi (Institutions, SchoolYears, Rooms, EducationCycles, Subjects, Teachers, Shifts, StudentClasses, CurriculumTemplates, …) nu există încă.
   Idempotent: dacă tabela există deja și conține migrațiile de bază, nu se schimbă nimic.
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

IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
BEGIN
    IF (SELECT COUNT(*) FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] IN (N'20260325100554_InitialCreate', N'20260325111840_AddDocumentDescription', N'20260325113942_AddDocumentOrder', N'20260325130659_AddDocumentContent', N'20260326072528_AddQuizzes', N'20260326075724_AddQuizSubmissions')) = 6
        PRINT N'Tabela __EFMigrationsHistory există deja și conține migrațiile de bază. Nu se modifică nimic.';
    ELSE
        RAISERROR(N'Tabela __EFMigrationsHistory există, dar nu conține toate migrațiile de bază. Scriptul a fost oprit; trimiteți conținutul tabelei echipei de dezvoltare.', 16, 1);
    SET NOEXEC ON;
END;
GO

-- Verificarea schemei existente față de modelul de la 20260326075724_AddQuizSubmissions
DECLARE @expected TABLE (TableName sysname, ColumnName sysname, DataType sysname, MaxLength int NULL, IsNullable varchar(3));
INSERT INTO @expected (TableName, ColumnName, DataType, MaxLength, IsNullable) VALUES
        (N'AnswerOptions', N'Id', N'int', NULL, N'NO'),
        (N'AnswerOptions', N'QuestionId', N'int', NULL, N'NO'),
        (N'AnswerOptions', N'Text', N'nvarchar', -1, N'NO'),
        (N'AnswerOptions', N'IsCorrect', N'bit', NULL, N'NO'),
        (N'Documents', N'Id', N'int', NULL, N'NO'),
        (N'Documents', N'SectionId', N'int', NULL, N'NO'),
        (N'Documents', N'FileName', N'nvarchar', -1, N'YES'),
        (N'Documents', N'FilePath', N'nvarchar', -1, N'YES'),
        (N'Documents', N'ContentType', N'nvarchar', -1, N'YES'),
        (N'Documents', N'UploadDate', N'datetime2', NULL, N'NO'),
        (N'Documents', N'Description', N'nvarchar', -1, N'YES'),
        (N'Documents', N'Order', N'int', NULL, N'NO'),
        (N'Documents', N'Content', N'nvarchar', -1, N'YES'),
        (N'Menus', N'Id', N'int', NULL, N'NO'),
        (N'Menus', N'Name', N'nvarchar', -1, N'NO'),
        (N'Menus', N'Order', N'int', NULL, N'NO'),
        (N'Questions', N'Id', N'int', NULL, N'NO'),
        (N'Questions', N'QuizId', N'int', NULL, N'NO'),
        (N'Questions', N'Text', N'nvarchar', -1, N'NO'),
        (N'Questions', N'IsMultipleChoice', N'bit', NULL, N'NO'),
        (N'QuizSubmissionAnswers', N'Id', N'int', NULL, N'NO'),
        (N'QuizSubmissionAnswers', N'QuizSubmissionId', N'int', NULL, N'NO'),
        (N'QuizSubmissionAnswers', N'QuestionId', N'int', NULL, N'NO'),
        (N'QuizSubmissionAnswers', N'AnswerOptionId', N'int', NULL, N'NO'),
        (N'QuizSubmissions', N'Id', N'int', NULL, N'NO'),
        (N'QuizSubmissions', N'QuizId', N'int', NULL, N'NO'),
        (N'QuizSubmissions', N'UserId', N'int', NULL, N'NO'),
        (N'QuizSubmissions', N'SubmissionDate', N'datetime2', NULL, N'NO'),
        (N'QuizSubmissions', N'Score', N'int', NULL, N'NO'),
        (N'QuizSubmissions', N'TotalQuestions', N'int', NULL, N'NO'),
        (N'Quizzes', N'Id', N'int', NULL, N'NO'),
        (N'Quizzes', N'SectionId', N'int', NULL, N'NO'),
        (N'Quizzes', N'Title', N'nvarchar', -1, N'NO'),
        (N'Quizzes', N'Description', N'nvarchar', -1, N'YES'),
        (N'Quizzes', N'IsActive', N'bit', NULL, N'NO'),
        (N'Sections', N'Id', N'int', NULL, N'NO'),
        (N'Sections', N'MenuId', N'int', NULL, N'NO'),
        (N'Sections', N'Title', N'nvarchar', -1, N'NO'),
        (N'Sections', N'IsPrivate', N'bit', NULL, N'NO'),
        (N'Users', N'Id', N'int', NULL, N'NO'),
        (N'Users', N'Username', N'nvarchar', -1, N'NO'),
        (N'Users', N'Password', N'nvarchar', -1, N'NO'),
        (N'Users', N'Role', N'nvarchar', -1, N'NO');

DECLARE @problems TABLE (Problem nvarchar(400));

INSERT INTO @problems (Problem)
SELECT e.TableName + N'.' + e.ColumnName + N': ' +
       CASE WHEN c.COLUMN_NAME IS NULL THEN N'lipsește'
            ELSE c.DATA_TYPE + ISNULL(N'(' + CASE c.CHARACTER_MAXIMUM_LENGTH WHEN -1 THEN N'max' ELSE CAST(c.CHARACTER_MAXIMUM_LENGTH AS nvarchar(10)) END + N')', N'') +
                 CASE c.IS_NULLABLE WHEN 'YES' THEN N' NULL' ELSE N' NOT NULL' END +
                 N', așteptat ' + e.DataType + ISNULL(N'(' + CASE e.MaxLength WHEN -1 THEN N'max' ELSE CAST(e.MaxLength AS nvarchar(10)) END + N')', N'') +
                 CASE e.IsNullable WHEN 'YES' THEN N' NULL' ELSE N' NOT NULL' END
       END
FROM @expected e
LEFT JOIN INFORMATION_SCHEMA.COLUMNS c
       ON c.TABLE_SCHEMA = N'dbo' AND c.TABLE_NAME = e.TableName AND c.COLUMN_NAME = e.ColumnName
WHERE c.COLUMN_NAME IS NULL
   OR c.DATA_TYPE <> e.DataType
   OR ISNULL(c.CHARACTER_MAXIMUM_LENGTH, -2) <> ISNULL(e.MaxLength, -2)
   OR c.IS_NULLABLE <> e.IsNullable;

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes i
    JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
    JOIN sys.columns col ON col.object_id = ic.object_id AND col.column_id = ic.column_id
    WHERE i.object_id = OBJECT_ID(N'[dbo].[Users]') AND i.is_primary_key = 1 AND col.name = N'Id'
      AND (SELECT COUNT(*) FROM sys.index_columns x WHERE x.object_id = i.object_id AND x.index_id = i.index_id) = 1)
    INSERT INTO @problems (Problem) VALUES (N'Users: lipsește cheia primară pe coloana Id');

INSERT INTO @problems (Problem)
SELECT N'Tabela ' + t.name + N' există deja (ar trebui creată de scripturile 01–10)'
FROM sys.tables t
WHERE SCHEMA_NAME(t.schema_id) = N'dbo' AND t.name IN (N'Institutions', N'InstitutionRequests', N'InstitutionRoles', N'UserInstitutions', N'UserInstitutionRoles', N'SchoolYears', N'CalendarPeriods', N'Buildings', N'BuildingDistances', N'RoomTypes', N'Rooms', N'EducationCycles', N'GradeLevels', N'EducationTracks', N'EducationTrackCycles', N'Profiles', N'Specializations', N'StudyRegimes', N'Subjects', N'ActivityTypes', N'SubjectActivityTypes', N'SubjectRoomRequirements', N'Teachers', N'TeacherInstitutions', N'TeacherSubjects', N'TeacherYearSettings', N'Shifts', N'ShiftBreaks', N'TimeSlots', N'ShiftGradeLevels', N'StudentClasses', N'StudentGroupSets', N'StudentGroups', N'StudentGroupSetSubjects', N'StandardNomenclatureItems', N'CurriculumComponents', N'CurriculumAreas', N'CurriculumTemplates', N'CurriculumTemplateGrades', N'CurriculumTemplateItems', N'CurriculumTemplateItemHours', N'CurriculumTemplateAreas', N'CurriculumTemplateComponents', N'CurriculumTemplateReferenceTotals', N'CurriculumTemplateActivityHours');

IF EXISTS (SELECT 1 FROM @problems)
BEGIN
    SELECT Problem AS [Diferențe față de schema așteptată] FROM @problems ORDER BY Problem;
    DECLARE @count int = (SELECT COUNT(*) FROM @problems);
    RAISERROR(N'Schema bazei nu corespunde migrației 20260326075724_AddQuizSubmissions (%d diferențe, listate mai sus). Nu s-a modificat nimic; trimiteți lista echipei de dezvoltare.', 16, 1, @count);
    SET NOEXEC ON;
END;
GO

BEGIN TRANSACTION;
    CREATE TABLE [dbo].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
    INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES (N'20260325100554_InitialCreate', N'10.0.5');
    INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES (N'20260325111840_AddDocumentDescription', N'10.0.5');
    INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES (N'20260325113942_AddDocumentOrder', N'10.0.5');
    INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES (N'20260325130659_AddDocumentContent', N'10.0.5');
    INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES (N'20260326072528_AddQuizzes', N'10.0.5');
    INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES (N'20260326075724_AddQuizSubmissions', N'10.0.5');
COMMIT;
GO

SET NOEXEC OFF;
GO
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
GO
