using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocumentPortal.Migrations
{
    /// <inheritdoc />
    public partial class AddTeachers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Teachers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FirstName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LastName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Teachers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Teachers_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "TeacherInstitutions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TeacherId = table.Column<int>(type: "int", nullable: false),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    ShortCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Color = table.Column<string>(type: "char(7)", unicode: false, fixedLength: true, maxLength: 7, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeacherInstitutions", x => x.Id);
                    table.UniqueConstraint("AK_TeacherInstitutions_Id_InstitutionId", x => new { x.Id, x.InstitutionId });
                    table.CheckConstraint("CK_TeacherInstitutions_Color", "[Color] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'");
                    table.ForeignKey(
                        name: "FK_TeacherInstitutions_Institutions_InstitutionId",
                        column: x => x.InstitutionId,
                        principalTable: "Institutions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TeacherInstitutions_Teachers_TeacherId",
                        column: x => x.TeacherId,
                        principalTable: "Teachers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TeacherSubjects",
                columns: table => new
                {
                    TeacherInstitutionId = table.Column<int>(type: "int", nullable: false),
                    SubjectId = table.Column<int>(type: "int", nullable: false),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeacherSubjects", x => new { x.TeacherInstitutionId, x.SubjectId });
                    table.CheckConstraint("CK_TeacherSubjects_PrimaryActive", "[IsPrimary] = 0 OR [IsActive] = 1");
                    table.ForeignKey(
                        name: "FK_TeacherSubjects_Subjects_SubjectId_InstitutionId",
                        columns: x => new { x.SubjectId, x.InstitutionId },
                        principalTable: "Subjects",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TeacherSubjects_TeacherInstitutions_TeacherInstitutionId_InstitutionId",
                        columns: x => new { x.TeacherInstitutionId, x.InstitutionId },
                        principalTable: "TeacherInstitutions",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TeacherYearSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    TeacherInstitutionId = table.Column<int>(type: "int", nullable: false),
                    SchoolYearId = table.Column<int>(type: "int", nullable: false),
                    EmploymentType = table.Column<byte>(type: "tinyint", nullable: true),
                    TeachingNormHours = table.Column<decimal>(type: "decimal(4,1)", precision: 4, scale: 1, nullable: true),
                    MaxWeeklyHours = table.Column<decimal>(type: "decimal(4,1)", precision: 4, scale: 1, nullable: true),
                    MinDailyHours = table.Column<byte>(type: "tinyint", nullable: true),
                    MaxDailyHours = table.Column<byte>(type: "tinyint", nullable: true),
                    MaxGapsPerDay = table.Column<byte>(type: "tinyint", nullable: true),
                    MaxGapsPerWeek = table.Column<byte>(type: "tinyint", nullable: true),
                    DesiredFreeDays = table.Column<byte>(type: "tinyint", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeacherYearSettings", x => x.Id);
                    table.CheckConstraint("CK_TeacherYearSettings_Daily", "([MinDailyHours] IS NULL OR [MinDailyHours] BETWEEN 1 AND 16) AND ([MaxDailyHours] IS NULL OR [MaxDailyHours] BETWEEN 1 AND 16) AND ([MinDailyHours] IS NULL OR [MaxDailyHours] IS NULL OR [MinDailyHours] <= [MaxDailyHours])");
                    table.CheckConstraint("CK_TeacherYearSettings_EmploymentType", "[EmploymentType] IS NULL OR [EmploymentType] BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_TeacherYearSettings_FreeDays", "[DesiredFreeDays] IS NULL OR [DesiredFreeDays] <= 6");
                    table.CheckConstraint("CK_TeacherYearSettings_Gaps", "([MaxGapsPerDay] IS NULL OR [MaxGapsPerDay] <= 10) AND ([MaxGapsPerWeek] IS NULL OR [MaxGapsPerWeek] <= 50) AND ([MaxGapsPerDay] IS NULL OR [MaxGapsPerWeek] IS NULL OR [MaxGapsPerDay] <= [MaxGapsPerWeek])");
                    table.CheckConstraint("CK_TeacherYearSettings_MaxWeekly", "[MaxWeeklyHours] IS NULL OR ([MaxWeeklyHours] > 0 AND [MaxWeeklyHours] <= 80 AND [MaxWeeklyHours] * 2 = FLOOR([MaxWeeklyHours] * 2))");
                    table.CheckConstraint("CK_TeacherYearSettings_Norm", "[TeachingNormHours] IS NULL OR ([TeachingNormHours] BETWEEN 0 AND 80 AND [TeachingNormHours] * 2 = FLOOR([TeachingNormHours] * 2))");
                    table.CheckConstraint("CK_TeacherYearSettings_NormMax", "[TeachingNormHours] IS NULL OR [MaxWeeklyHours] IS NULL OR [MaxWeeklyHours] >= [TeachingNormHours]");
                    table.ForeignKey(
                        name: "FK_TeacherYearSettings_SchoolYears_SchoolYearId_InstitutionId",
                        columns: x => new { x.SchoolYearId, x.InstitutionId },
                        principalTable: "SchoolYears",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TeacherYearSettings_TeacherInstitutions_TeacherInstitutionId_InstitutionId",
                        columns: x => new { x.TeacherInstitutionId, x.InstitutionId },
                        principalTable: "TeacherInstitutions",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TeacherInstitutions_InstitutionId_ShortCode",
                table: "TeacherInstitutions",
                columns: new[] { "InstitutionId", "ShortCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TeacherInstitutions_TeacherId_InstitutionId",
                table: "TeacherInstitutions",
                columns: new[] { "TeacherId", "InstitutionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Teachers_LastName_FirstName",
                table: "Teachers",
                columns: new[] { "LastName", "FirstName" });

            migrationBuilder.CreateIndex(
                name: "UX_Teachers_UserId",
                table: "Teachers",
                column: "UserId",
                unique: true,
                filter: "[UserId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TeacherSubjects_SubjectId_InstitutionId",
                table: "TeacherSubjects",
                columns: new[] { "SubjectId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_TeacherSubjects_TeacherInstitutionId_InstitutionId",
                table: "TeacherSubjects",
                columns: new[] { "TeacherInstitutionId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "UX_TeacherSubjects_Primary",
                table: "TeacherSubjects",
                column: "TeacherInstitutionId",
                unique: true,
                filter: "[IsPrimary] = 1 AND [IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_TeacherYearSettings_SchoolYearId_InstitutionId",
                table: "TeacherYearSettings",
                columns: new[] { "SchoolYearId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_TeacherYearSettings_TeacherInstitutionId_InstitutionId",
                table: "TeacherYearSettings",
                columns: new[] { "TeacherInstitutionId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_TeacherYearSettings_TeacherInstitutionId_SchoolYearId",
                table: "TeacherYearSettings",
                columns: new[] { "TeacherInstitutionId", "SchoolYearId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TeacherSubjects");

            migrationBuilder.DropTable(
                name: "TeacherYearSettings");

            migrationBuilder.DropTable(
                name: "TeacherInstitutions");

            migrationBuilder.DropTable(
                name: "Teachers");
        }
    }
}
