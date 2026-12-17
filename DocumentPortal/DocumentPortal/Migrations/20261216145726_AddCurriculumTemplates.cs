using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace DocumentPortal.Migrations
{
    /// <inheritdoc />
    public partial class AddCurriculumTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "StandardItemId",
                table: "Subjects",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StandardItemId",
                table: "StudyRegimes",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StandardItemId",
                table: "Specializations",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StandardItemId",
                table: "Profiles",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StandardItemId",
                table: "EducationTracks",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StandardItemId",
                table: "EducationCycles",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CurriculumAreas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CurriculumAreas", x => x.Id);
                    table.CheckConstraint("CK_CurriculumAreas_DisplayOrder", "[DisplayOrder] BETWEEN 0 AND 9999");
                });

            migrationBuilder.CreateTable(
                name: "CurriculumComponents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CurriculumComponents", x => x.Id);
                    table.CheckConstraint("CK_CurriculumComponents_DisplayOrder", "[DisplayOrder] BETWEEN 0 AND 9999");
                });

            migrationBuilder.CreateTable(
                name: "CurriculumTemplates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<int>(type: "int", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    SourceTemplateId = table.Column<int>(type: "int", nullable: true),
                    PreviousVersionId = table.Column<int>(type: "int", nullable: true),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    EducationCycleCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    EducationTrackCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ProfileCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    SpecializationCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    StudyRegimeCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    EducationFormCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TeachingLanguageCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    EntryGradeNumber = table.Column<byte>(type: "tinyint", nullable: false),
                    ApplicableFromCohortYear = table.Column<short>(type: "smallint", nullable: true),
                    ApplicableToCohortYear = table.Column<short>(type: "smallint", nullable: true),
                    EffectiveFromSchoolYear = table.Column<short>(type: "smallint", nullable: true),
                    EffectiveToSchoolYear = table.Column<short>(type: "smallint", nullable: true),
                    IsOfficial = table.Column<bool>(type: "bit", nullable: false),
                    IsModifiedFromSource = table.Column<bool>(type: "bit", nullable: false),
                    SourceDocumentName = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    SourceDocumentNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SourceDocumentDate = table.Column<DateTime>(type: "date", nullable: true),
                    SourceAnnex = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SourceUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    EducationCycleId = table.Column<int>(type: "int", nullable: true),
                    EducationTrackId = table.Column<int>(type: "int", nullable: true),
                    ProfileId = table.Column<int>(type: "int", nullable: true),
                    SpecializationId = table.Column<int>(type: "int", nullable: true),
                    StudyRegimeId = table.Column<int>(type: "int", nullable: true),
                    PublishedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    PublishedByUserId = table.Column<int>(type: "int", nullable: true),
                    ArchivedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CurriculumTemplates", x => x.Id);
                    table.CheckConstraint("CK_CurriculumTemplates_Cohorts", "[ApplicableFromCohortYear] IS NULL OR [ApplicableToCohortYear] IS NULL OR [ApplicableFromCohortYear] <= [ApplicableToCohortYear]");
                    table.CheckConstraint("CK_CurriculumTemplates_Effective", "[EffectiveFromSchoolYear] IS NULL OR [EffectiveToSchoolYear] IS NULL OR [EffectiveFromSchoolYear] <= [EffectiveToSchoolYear]");
                    table.CheckConstraint("CK_CurriculumTemplates_EntryGrade", "[EntryGradeNumber] BETWEEN 0 AND 14");
                    table.CheckConstraint("CK_CurriculumTemplates_GlobalScope", "[InstitutionId] IS NOT NULL OR ([EducationCycleId] IS NULL AND [EducationTrackId] IS NULL AND [ProfileId] IS NULL AND [SpecializationId] IS NULL AND [StudyRegimeId] IS NULL AND [EducationCycleCode] IS NOT NULL AND [IsModifiedFromSource] = 0)");
                    table.CheckConstraint("CK_CurriculumTemplates_InstitutionCycle", "[InstitutionId] IS NULL OR [EducationCycleId] IS NOT NULL");
                    table.CheckConstraint("CK_CurriculumTemplates_Official", "[IsOfficial] = 0 OR [InstitutionId] IS NULL");
                    table.CheckConstraint("CK_CurriculumTemplates_Status", "[Status] BETWEEN 1 AND 3");
                    table.CheckConstraint("CK_CurriculumTemplates_Version", "[VersionNumber] BETWEEN 1 AND 999");
                    table.CheckConstraint("CK_CurriculumTemplates_Years", "COALESCE([ApplicableFromCohortYear], 1990) BETWEEN 1990 AND 2100 AND COALESCE([ApplicableToCohortYear], 1990) BETWEEN 1990 AND 2100 AND COALESCE([EffectiveFromSchoolYear], 1990) BETWEEN 1990 AND 2100 AND COALESCE([EffectiveToSchoolYear], 1990) BETWEEN 1990 AND 2100");
                    table.ForeignKey(
                        name: "FK_CurriculumTemplates_CurriculumTemplates_PreviousVersionId",
                        column: x => x.PreviousVersionId,
                        principalTable: "CurriculumTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplates_CurriculumTemplates_SourceTemplateId",
                        column: x => x.SourceTemplateId,
                        principalTable: "CurriculumTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplates_EducationCycles_EducationCycleId_InstitutionId",
                        columns: x => new { x.EducationCycleId, x.InstitutionId },
                        principalTable: "EducationCycles",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplates_EducationTracks_EducationTrackId_InstitutionId",
                        columns: x => new { x.EducationTrackId, x.InstitutionId },
                        principalTable: "EducationTracks",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplates_Institutions_InstitutionId",
                        column: x => x.InstitutionId,
                        principalTable: "Institutions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplates_Profiles_ProfileId_InstitutionId",
                        columns: x => new { x.ProfileId, x.InstitutionId },
                        principalTable: "Profiles",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplates_Specializations_SpecializationId_InstitutionId",
                        columns: x => new { x.SpecializationId, x.InstitutionId },
                        principalTable: "Specializations",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplates_StudyRegimes_StudyRegimeId_InstitutionId",
                        columns: x => new { x.StudyRegimeId, x.InstitutionId },
                        principalTable: "StudyRegimes",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StandardNomenclatureItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Kind = table.Column<byte>(type: "tinyint", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ShortName = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ParentId = table.Column<int>(type: "int", nullable: true),
                    GradeFrom = table.Column<byte>(type: "tinyint", nullable: true),
                    GradeTo = table.Column<byte>(type: "tinyint", nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StandardNomenclatureItems", x => x.Id);
                    table.CheckConstraint("CK_StandardNomenclatureItems_DisplayOrder", "[DisplayOrder] BETWEEN 0 AND 9999");
                    table.CheckConstraint("CK_StandardNomenclatureItems_Grades", "([Kind] = 1 AND [GradeFrom] IS NOT NULL AND [GradeTo] IS NOT NULL AND [GradeFrom] <= [GradeTo] AND [GradeTo] <= 14) OR ([Kind] <> 1 AND [GradeFrom] IS NULL AND [GradeTo] IS NULL)");
                    table.CheckConstraint("CK_StandardNomenclatureItems_Kind", "[Kind] BETWEEN 1 AND 8");
                    table.CheckConstraint("CK_StandardNomenclatureItems_Parent", "([Kind] IN (3, 4) AND [ParentId] IS NOT NULL) OR ([Kind] NOT IN (3, 4) AND [ParentId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_StandardNomenclatureItems_StandardNomenclatureItems_ParentId",
                        column: x => x.ParentId,
                        principalTable: "StandardNomenclatureItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CurriculumTemplateGrades",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CurriculumTemplateId = table.Column<int>(type: "int", nullable: false),
                    InstitutionId = table.Column<int>(type: "int", nullable: true),
                    GradeNumber = table.Column<byte>(type: "tinyint", nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CurriculumTemplateGrades", x => x.Id);
                    table.UniqueConstraint("AK_CurriculumTemplateGrades_Id_CurriculumTemplateId", x => new { x.Id, x.CurriculumTemplateId });
                    table.CheckConstraint("CK_CurriculumTemplateGrades_DisplayOrder", "[DisplayOrder] BETWEEN 0 AND 9999");
                    table.CheckConstraint("CK_CurriculumTemplateGrades_GradeNumber", "[GradeNumber] BETWEEN 0 AND 14");
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateGrades_CurriculumTemplates_CurriculumTemplateId",
                        column: x => x.CurriculumTemplateId,
                        principalTable: "CurriculumTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CurriculumTemplateItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CurriculumTemplateId = table.Column<int>(type: "int", nullable: false),
                    InstitutionId = table.Column<int>(type: "int", nullable: true),
                    CurriculumAreaId = table.Column<int>(type: "int", nullable: true),
                    CurriculumComponentId = table.Column<int>(type: "int", nullable: true),
                    StandardSubjectId = table.Column<int>(type: "int", nullable: true),
                    SubjectId = table.Column<int>(type: "int", nullable: true),
                    Label = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ActivityTypeId = table.Column<int>(type: "int", nullable: true),
                    Requirement = table.Column<byte>(type: "tinyint", nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CurriculumTemplateItems", x => x.Id);
                    table.UniqueConstraint("AK_CurriculumTemplateItems_Id_CurriculumTemplateId", x => new { x.Id, x.CurriculumTemplateId });
                    table.CheckConstraint("CK_CurriculumTemplateItems_DisplayOrder", "[DisplayOrder] BETWEEN 0 AND 9999");
                    table.CheckConstraint("CK_CurriculumTemplateItems_GlobalSubject", "[InstitutionId] IS NOT NULL OR [SubjectId] IS NULL");
                    table.CheckConstraint("CK_CurriculumTemplateItems_Requirement", "[Requirement] BETWEEN 1 AND 2");
                    table.CheckConstraint("CK_CurriculumTemplateItems_Subject", "[StandardSubjectId] IS NOT NULL OR [SubjectId] IS NOT NULL OR LEN([Label]) > 0");
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateItems_ActivityTypes_ActivityTypeId",
                        column: x => x.ActivityTypeId,
                        principalTable: "ActivityTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateItems_CurriculumAreas_CurriculumAreaId",
                        column: x => x.CurriculumAreaId,
                        principalTable: "CurriculumAreas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateItems_CurriculumComponents_CurriculumComponentId",
                        column: x => x.CurriculumComponentId,
                        principalTable: "CurriculumComponents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateItems_CurriculumTemplates_CurriculumTemplateId",
                        column: x => x.CurriculumTemplateId,
                        principalTable: "CurriculumTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateItems_StandardNomenclatureItems_StandardSubjectId",
                        column: x => x.StandardSubjectId,
                        principalTable: "StandardNomenclatureItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateItems_Subjects_SubjectId_InstitutionId",
                        columns: x => new { x.SubjectId, x.InstitutionId },
                        principalTable: "Subjects",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CurriculumTemplateItemHours",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CurriculumTemplateId = table.Column<int>(type: "int", nullable: false),
                    InstitutionId = table.Column<int>(type: "int", nullable: true),
                    CurriculumTemplateItemId = table.Column<int>(type: "int", nullable: false),
                    CurriculumTemplateGradeId = table.Column<int>(type: "int", nullable: false),
                    WeeklyHours = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    MinWeeklyHours = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    MaxWeeklyHours = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    AnnualHours = table.Column<short>(type: "smallint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CurriculumTemplateItemHours", x => x.Id);
                    table.CheckConstraint("CK_CurriculumTemplateItemHours_Any", "[WeeklyHours] IS NOT NULL OR [MinWeeklyHours] IS NOT NULL OR [MaxWeeklyHours] IS NOT NULL OR [AnnualHours] IS NOT NULL");
                    table.CheckConstraint("CK_CurriculumTemplateItemHours_Interval", "([MinWeeklyHours] IS NULL OR [MaxWeeklyHours] IS NULL OR [MinWeeklyHours] <= [MaxWeeklyHours]) AND ([WeeklyHours] IS NULL OR [MinWeeklyHours] IS NULL OR [WeeklyHours] >= [MinWeeklyHours]) AND ([WeeklyHours] IS NULL OR [MaxWeeklyHours] IS NULL OR [WeeklyHours] <= [MaxWeeklyHours])");
                    table.CheckConstraint("CK_CurriculumTemplateItemHours_Values", "([WeeklyHours] IS NULL OR [WeeklyHours] BETWEEN 0 AND 60) AND ([MinWeeklyHours] IS NULL OR [MinWeeklyHours] BETWEEN 0 AND 60) AND ([MaxWeeklyHours] IS NULL OR [MaxWeeklyHours] BETWEEN 0 AND 60) AND ([AnnualHours] IS NULL OR [AnnualHours] BETWEEN 0 AND 2000)");
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateItemHours_CurriculumTemplateGrades_CurriculumTemplateGradeId_CurriculumTemplateId",
                        columns: x => new { x.CurriculumTemplateGradeId, x.CurriculumTemplateId },
                        principalTable: "CurriculumTemplateGrades",
                        principalColumns: new[] { "Id", "CurriculumTemplateId" });
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateItemHours_CurriculumTemplateItems_CurriculumTemplateItemId_CurriculumTemplateId",
                        columns: x => new { x.CurriculumTemplateItemId, x.CurriculumTemplateId },
                        principalTable: "CurriculumTemplateItems",
                        principalColumns: new[] { "Id", "CurriculumTemplateId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "CurriculumAreas",
                columns: new[] { "Id", "Code", "CreatedAt", "CreatedByUserId", "Description", "DisplayOrder", "IsActive", "Name", "UpdatedAt", "UpdatedByUserId" },
                values: new object[,]
                {
                    { 1, "LC", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 10, true, "Limbă și comunicare", null, null },
                    { 2, "MSN", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 20, true, "Matematică și științe ale naturii", null, null },
                    { 3, "OS", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 30, true, "Om și societate", null, null },
                    { 4, "ARTE", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 40, true, "Arte", null, null },
                    { 5, "EFS", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 50, true, "Educație fizică, sport și sănătate", null, null },
                    { 6, "TEH", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 60, true, "Tehnologii", null, null },
                    { 7, "CO", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 70, true, "Consiliere și orientare", null, null }
                });

            migrationBuilder.InsertData(
                table: "CurriculumComponents",
                columns: new[] { "Id", "Code", "CreatedAt", "CreatedByUserId", "Description", "DisplayOrder", "IsActive", "Name", "UpdatedAt", "UpdatedByUserId" },
                values: new object[,]
                {
                    { 1, "TC", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 10, true, "Trunchi comun", null, null },
                    { 2, "CD", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 20, true, "Curriculum diferențiat", null, null },
                    { 3, "CDS", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 30, true, "Curriculum la decizia școlii", null, null },
                    { 4, "CDL", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 40, true, "Curriculum în dezvoltare locală", null, null },
                    { 5, "CS", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 50, true, "Curriculum de specialitate", null, null },
                    { 6, "CDEOS", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 60, true, "Curriculum la decizia elevului din oferta școlii", null, null }
                });

            migrationBuilder.InsertData(
                table: "StandardNomenclatureItems",
                columns: new[] { "Id", "Code", "CreatedAt", "CreatedByUserId", "Description", "DisplayOrder", "GradeFrom", "GradeTo", "IsActive", "Kind", "Name", "ParentId", "ShortName", "UpdatedAt", "UpdatedByUserId" },
                values: new object[,]
                {
                    { 1, "PRI", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 10, (byte)0, (byte)4, true, (byte)1, "Învățământ primar", null, null, null, null },
                    { 2, "GIM", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 20, (byte)5, (byte)8, true, (byte)1, "Învățământ gimnazial", null, null, null, null },
                    { 3, "LIC", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 30, (byte)9, (byte)12, true, (byte)1, "Învățământ liceal", null, null, null, null },
                    { 11, "TEO", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 40, null, null, true, (byte)2, "Teoretică", null, null, null, null },
                    { 12, "TEH", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 50, null, null, true, (byte)2, "Tehnologică", null, null, null, null },
                    { 13, "VOC", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 60, null, null, true, (byte)2, "Vocațională", null, null, null, null },
                    { 51, "NORMAL", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 210, null, null, true, (byte)5, "Normal", null, null, null, null },
                    { 52, "INTENSIV", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 220, null, null, true, (byte)5, "Intensiv", null, null, null, null },
                    { 53, "BILINGV", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 230, null, null, true, (byte)5, "Bilingv", null, null, null, null },
                    { 101, "LLR", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 270, null, null, true, (byte)6, "Limba și literatura română", null, "Rom", null, null },
                    { 102, "MATE", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 280, null, null, true, (byte)6, "Matematică", null, "Mat", null, null },
                    { 103, "INFO", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 290, null, null, true, (byte)6, "Informatică", null, "Info", null, null },
                    { 104, "TIC", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 300, null, null, true, (byte)6, "Tehnologia informației și a comunicațiilor", null, "TIC", null, null },
                    { 105, "INFOTIC", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 310, null, null, true, (byte)6, "Informatică și TIC", null, "Info-TIC", null, null },
                    { 106, "FIZ", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 320, null, null, true, (byte)6, "Fizică", null, "Fiz", null, null },
                    { 107, "CHIM", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 330, null, null, true, (byte)6, "Chimie", null, "Chim", null, null },
                    { 108, "BIO", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 340, null, null, true, (byte)6, "Biologie", null, "Bio", null, null },
                    { 109, "IST", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 350, null, null, true, (byte)6, "Istorie", null, "Ist", null, null },
                    { 110, "GEO", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 360, null, null, true, (byte)6, "Geografie", null, "Geo", null, null },
                    { 111, "ENG", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 370, null, null, true, (byte)6, "Limba engleză", null, "Engl", null, null },
                    { 112, "FRA", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 380, null, null, true, (byte)6, "Limba franceză", null, "Fr", null, null },
                    { 113, "GER", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 390, null, null, true, (byte)6, "Limba germană", null, "Germ", null, null },
                    { 114, "SPA", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 400, null, null, true, (byte)6, "Limba spaniolă", null, "Sp", null, null },
                    { 115, "EFS", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 410, null, null, true, (byte)6, "Educație fizică și sport", null, "EFS", null, null },
                    { 116, "MUZ", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 420, null, null, true, (byte)6, "Educație muzicală", null, "Muz", null, null },
                    { 117, "PLAST", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 430, null, null, true, (byte)6, "Educație plastică", null, "Plast", null, null },
                    { 118, "TEHN", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 440, null, null, true, (byte)6, "Educație tehnologică", null, "Tehn", null, null },
                    { 119, "EDSOC", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 450, null, null, true, (byte)6, "Educație socială", null, "Ed.soc", null, null },
                    { 120, "REL", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 460, null, null, true, (byte)6, "Religie", null, "Rel", null, null },
                    { 121, "LOG", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 470, null, null, true, (byte)6, "Logică", null, "Log", null, null },
                    { 122, "PSIH", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 480, null, null, true, (byte)6, "Psihologie", null, "Psih", null, null },
                    { 123, "ECON", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 490, null, null, true, (byte)6, "Economie", null, "Ec", null, null },
                    { 124, "SOC", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 500, null, null, true, (byte)6, "Sociologie", null, "Soc", null, null },
                    { 125, "FIL", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 510, null, null, true, (byte)6, "Filosofie", null, "Fil", null, null },
                    { 126, "CONS", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 520, null, null, true, (byte)6, "Consiliere și orientare", null, "Cons", null, null },
                    { 127, "DIR", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 530, null, null, true, (byte)6, "Dirigenție", null, "Dir", null, null },
                    { 201, "ZI", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 240, null, null, true, (byte)7, "Cu frecvență – cursuri de zi", null, null, null, null },
                    { 202, "SERAL", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 250, null, null, true, (byte)7, "Cu frecvență – cursuri serale", null, null, null, null },
                    { 203, "FR", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 260, null, null, true, (byte)7, "Cu frecvență redusă", null, null, null, null },
                    { 301, "RO", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 540, null, null, true, (byte)8, "Română", null, null, null, null },
                    { 302, "HU", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 550, null, null, true, (byte)8, "Maghiară", null, null, null, null },
                    { 303, "DE", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 560, null, null, true, (byte)8, "Germană", null, null, null, null },
                    { 304, "UK", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 570, null, null, true, (byte)8, "Ucraineană", null, null, null, null },
                    { 305, "SR", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 580, null, null, true, (byte)8, "Sârbă", null, null, null, null },
                    { 306, "SK", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 590, null, null, true, (byte)8, "Slovacă", null, null, null, null },
                    { 307, "CS", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 600, null, null, true, (byte)8, "Cehă", null, null, null, null },
                    { 308, "HR", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 610, null, null, true, (byte)8, "Croată", null, null, null, null },
                    { 309, "BG", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 620, null, null, true, (byte)8, "Bulgară", null, null, null, null },
                    { 310, "TR", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 630, null, null, true, (byte)8, "Turcă", null, null, null, null },
                    { 311, "EN", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 640, null, null, true, (byte)8, "Engleză", null, null, null, null },
                    { 312, "FR", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 650, null, null, true, (byte)8, "Franceză", null, null, null, null },
                    { 313, "ES", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 660, null, null, true, (byte)8, "Spaniolă", null, null, null, null },
                    { 314, "IT", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 670, null, null, true, (byte)8, "Italiană", null, null, null, null },
                    { 21, "REAL", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 70, null, null, true, (byte)3, "Real", 11, null, null, null },
                    { 22, "UMAN", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 80, null, null, true, (byte)3, "Umanist", 11, null, null, null },
                    { 23, "TEHNIC", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 90, null, null, true, (byte)3, "Tehnic", 12, null, null, null },
                    { 24, "SERV", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 100, null, null, true, (byte)3, "Servicii", 12, null, null, null },
                    { 25, "RNPM", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 110, null, null, true, (byte)3, "Resurse naturale și protecția mediului", 12, null, null, null },
                    { 26, "ART", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 120, null, null, true, (byte)3, "Artistic", 13, null, null, null },
                    { 27, "SPORT", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 130, null, null, true, (byte)3, "Sportiv", 13, null, null, null },
                    { 28, "PED", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 140, null, null, true, (byte)3, "Pedagogic", 13, null, null, null },
                    { 29, "TEOL", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 150, null, null, true, (byte)3, "Teologic", 13, null, null, null },
                    { 30, "MIL", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 160, null, null, true, (byte)3, "Militar", 13, null, null, null },
                    { 41, "MI", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 170, null, null, true, (byte)4, "Matematică-informatică", 21, "Mate-info", null, null },
                    { 42, "SN", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 180, null, null, true, (byte)4, "Științe ale naturii", 21, "Șt. naturii", null, null },
                    { 43, "FIL", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 190, null, null, true, (byte)4, "Filologie", 22, "Filologie", null, null },
                    { 44, "SS", new DateTime(2026, 12, 17, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 200, null, null, true, (byte)4, "Științe sociale", 22, "Șt. sociale", null, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Subjects_StandardItemId",
                table: "Subjects",
                column: "StandardItemId");

            migrationBuilder.CreateIndex(
                name: "UX_Subjects_StandardItem",
                table: "Subjects",
                columns: new[] { "InstitutionId", "StandardItemId" },
                unique: true,
                filter: "[StandardItemId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StudyRegimes_StandardItemId",
                table: "StudyRegimes",
                column: "StandardItemId");

            migrationBuilder.CreateIndex(
                name: "UX_StudyRegimes_StandardItem",
                table: "StudyRegimes",
                columns: new[] { "InstitutionId", "StandardItemId" },
                unique: true,
                filter: "[StandardItemId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Specializations_StandardItemId",
                table: "Specializations",
                column: "StandardItemId");

            migrationBuilder.CreateIndex(
                name: "UX_Specializations_StandardItem",
                table: "Specializations",
                columns: new[] { "InstitutionId", "StandardItemId" },
                unique: true,
                filter: "[StandardItemId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Profiles_StandardItemId",
                table: "Profiles",
                column: "StandardItemId");

            migrationBuilder.CreateIndex(
                name: "UX_Profiles_StandardItem",
                table: "Profiles",
                columns: new[] { "InstitutionId", "StandardItemId" },
                unique: true,
                filter: "[StandardItemId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EducationTracks_StandardItemId",
                table: "EducationTracks",
                column: "StandardItemId");

            migrationBuilder.CreateIndex(
                name: "UX_EducationTracks_StandardItem",
                table: "EducationTracks",
                columns: new[] { "InstitutionId", "StandardItemId" },
                unique: true,
                filter: "[StandardItemId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EducationCycles_StandardItemId",
                table: "EducationCycles",
                column: "StandardItemId");

            migrationBuilder.CreateIndex(
                name: "UX_EducationCycles_StandardItem",
                table: "EducationCycles",
                columns: new[] { "InstitutionId", "StandardItemId" },
                unique: true,
                filter: "[StandardItemId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumAreas_Code",
                table: "CurriculumAreas",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumAreas_Name",
                table: "CurriculumAreas",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumComponents_Code",
                table: "CurriculumComponents",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumComponents_Name",
                table: "CurriculumComponents",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateGrades_CurriculumTemplateId_GradeNumber",
                table: "CurriculumTemplateGrades",
                columns: new[] { "CurriculumTemplateId", "GradeNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateItemHours_CurriculumTemplateGradeId_CurriculumTemplateId",
                table: "CurriculumTemplateItemHours",
                columns: new[] { "CurriculumTemplateGradeId", "CurriculumTemplateId" });

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateItemHours_CurriculumTemplateItemId_CurriculumTemplateGradeId",
                table: "CurriculumTemplateItemHours",
                columns: new[] { "CurriculumTemplateItemId", "CurriculumTemplateGradeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateItemHours_CurriculumTemplateItemId_CurriculumTemplateId",
                table: "CurriculumTemplateItemHours",
                columns: new[] { "CurriculumTemplateItemId", "CurriculumTemplateId" });

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateItems_ActivityTypeId",
                table: "CurriculumTemplateItems",
                column: "ActivityTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateItems_CurriculumAreaId",
                table: "CurriculumTemplateItems",
                column: "CurriculumAreaId");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateItems_CurriculumComponentId",
                table: "CurriculumTemplateItems",
                column: "CurriculumComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateItems_CurriculumTemplateId_DisplayOrder",
                table: "CurriculumTemplateItems",
                columns: new[] { "CurriculumTemplateId", "DisplayOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateItems_StandardSubjectId",
                table: "CurriculumTemplateItems",
                column: "StandardSubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateItems_SubjectId_InstitutionId",
                table: "CurriculumTemplateItems",
                columns: new[] { "SubjectId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplates_EducationCycleId_InstitutionId",
                table: "CurriculumTemplates",
                columns: new[] { "EducationCycleId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplates_EducationTrackId_InstitutionId",
                table: "CurriculumTemplates",
                columns: new[] { "EducationTrackId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplates_PreviousVersionId",
                table: "CurriculumTemplates",
                column: "PreviousVersionId",
                unique: true,
                filter: "[PreviousVersionId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplates_ProfileId_InstitutionId",
                table: "CurriculumTemplates",
                columns: new[] { "ProfileId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplates_Source",
                table: "CurriculumTemplates",
                columns: new[] { "InstitutionId", "SourceTemplateId" });

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplates_SourceTemplateId",
                table: "CurriculumTemplates",
                column: "SourceTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplates_SpecializationId_InstitutionId",
                table: "CurriculumTemplates",
                columns: new[] { "SpecializationId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplates_Status_EducationCycleCode",
                table: "CurriculumTemplates",
                columns: new[] { "Status", "EducationCycleCode" });

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplates_StudyRegimeId_InstitutionId",
                table: "CurriculumTemplates",
                columns: new[] { "StudyRegimeId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "UX_CurriculumTemplates_Family_Version",
                table: "CurriculumTemplates",
                columns: new[] { "InstitutionId", "Code", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StandardNomenclatureItems_Kind_Code",
                table: "StandardNomenclatureItems",
                columns: new[] { "Kind", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StandardNomenclatureItems_ParentId",
                table: "StandardNomenclatureItems",
                column: "ParentId");

            migrationBuilder.AddForeignKey(
                name: "FK_EducationCycles_StandardNomenclatureItems_StandardItemId",
                table: "EducationCycles",
                column: "StandardItemId",
                principalTable: "StandardNomenclatureItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EducationTracks_StandardNomenclatureItems_StandardItemId",
                table: "EducationTracks",
                column: "StandardItemId",
                principalTable: "StandardNomenclatureItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Profiles_StandardNomenclatureItems_StandardItemId",
                table: "Profiles",
                column: "StandardItemId",
                principalTable: "StandardNomenclatureItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Specializations_StandardNomenclatureItems_StandardItemId",
                table: "Specializations",
                column: "StandardItemId",
                principalTable: "StandardNomenclatureItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StudyRegimes_StandardNomenclatureItems_StandardItemId",
                table: "StudyRegimes",
                column: "StandardItemId",
                principalTable: "StandardNomenclatureItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Subjects_StandardNomenclatureItems_StandardItemId",
                table: "Subjects",
                column: "StandardItemId",
                principalTable: "StandardNomenclatureItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EducationCycles_StandardNomenclatureItems_StandardItemId",
                table: "EducationCycles");

            migrationBuilder.DropForeignKey(
                name: "FK_EducationTracks_StandardNomenclatureItems_StandardItemId",
                table: "EducationTracks");

            migrationBuilder.DropForeignKey(
                name: "FK_Profiles_StandardNomenclatureItems_StandardItemId",
                table: "Profiles");

            migrationBuilder.DropForeignKey(
                name: "FK_Specializations_StandardNomenclatureItems_StandardItemId",
                table: "Specializations");

            migrationBuilder.DropForeignKey(
                name: "FK_StudyRegimes_StandardNomenclatureItems_StandardItemId",
                table: "StudyRegimes");

            migrationBuilder.DropForeignKey(
                name: "FK_Subjects_StandardNomenclatureItems_StandardItemId",
                table: "Subjects");

            migrationBuilder.DropTable(
                name: "CurriculumTemplateItemHours");

            migrationBuilder.DropTable(
                name: "CurriculumTemplateGrades");

            migrationBuilder.DropTable(
                name: "CurriculumTemplateItems");

            migrationBuilder.DropTable(
                name: "CurriculumAreas");

            migrationBuilder.DropTable(
                name: "CurriculumComponents");

            migrationBuilder.DropTable(
                name: "CurriculumTemplates");

            migrationBuilder.DropTable(
                name: "StandardNomenclatureItems");

            migrationBuilder.DropIndex(
                name: "IX_Subjects_StandardItemId",
                table: "Subjects");

            migrationBuilder.DropIndex(
                name: "UX_Subjects_StandardItem",
                table: "Subjects");

            migrationBuilder.DropIndex(
                name: "IX_StudyRegimes_StandardItemId",
                table: "StudyRegimes");

            migrationBuilder.DropIndex(
                name: "UX_StudyRegimes_StandardItem",
                table: "StudyRegimes");

            migrationBuilder.DropIndex(
                name: "IX_Specializations_StandardItemId",
                table: "Specializations");

            migrationBuilder.DropIndex(
                name: "UX_Specializations_StandardItem",
                table: "Specializations");

            migrationBuilder.DropIndex(
                name: "IX_Profiles_StandardItemId",
                table: "Profiles");

            migrationBuilder.DropIndex(
                name: "UX_Profiles_StandardItem",
                table: "Profiles");

            migrationBuilder.DropIndex(
                name: "IX_EducationTracks_StandardItemId",
                table: "EducationTracks");

            migrationBuilder.DropIndex(
                name: "UX_EducationTracks_StandardItem",
                table: "EducationTracks");

            migrationBuilder.DropIndex(
                name: "IX_EducationCycles_StandardItemId",
                table: "EducationCycles");

            migrationBuilder.DropIndex(
                name: "UX_EducationCycles_StandardItem",
                table: "EducationCycles");

            migrationBuilder.DropColumn(
                name: "StandardItemId",
                table: "Subjects");

            migrationBuilder.DropColumn(
                name: "StandardItemId",
                table: "StudyRegimes");

            migrationBuilder.DropColumn(
                name: "StandardItemId",
                table: "Specializations");

            migrationBuilder.DropColumn(
                name: "StandardItemId",
                table: "Profiles");

            migrationBuilder.DropColumn(
                name: "StandardItemId",
                table: "EducationTracks");

            migrationBuilder.DropColumn(
                name: "StandardItemId",
                table: "EducationCycles");
        }
    }
}
