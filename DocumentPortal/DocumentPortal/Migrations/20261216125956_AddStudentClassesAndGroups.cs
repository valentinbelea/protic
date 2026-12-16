using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocumentPortal.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentClassesAndGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_Rooms_Id_InstitutionId",
                table: "Rooms",
                columns: new[] { "Id", "InstitutionId" });

            migrationBuilder.CreateTable(
                name: "StudentClasses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    SchoolYearId = table.Column<int>(type: "int", nullable: false),
                    GradeLevelId = table.Column<int>(type: "int", nullable: false),
                    Suffix = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SpecializationId = table.Column<int>(type: "int", nullable: true),
                    StudyRegimeId = table.Column<int>(type: "int", nullable: true),
                    IntensiveSubjectId = table.Column<int>(type: "int", nullable: true),
                    TeachingLanguage = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    StudentCount = table.Column<short>(type: "smallint", nullable: false),
                    ShiftId = table.Column<int>(type: "int", nullable: false),
                    IsShiftInherited = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    HomeRoomId = table.Column<int>(type: "int", nullable: true),
                    FormTeacherInstitutionId = table.Column<int>(type: "int", nullable: true),
                    PreviousYearClassId = table.Column<int>(type: "int", nullable: true),
                    Color = table.Column<string>(type: "char(7)", unicode: false, fixedLength: true, maxLength: 7, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentClasses", x => x.Id);
                    table.UniqueConstraint("AK_StudentClasses_Id_InstitutionId", x => new { x.Id, x.InstitutionId });
                    table.CheckConstraint("CK_StudentClasses_Color", "[Color] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'");
                    table.CheckConstraint("CK_StudentClasses_StudentCount", "[StudentCount] BETWEEN 0 AND 999");
                    table.CheckConstraint("CK_StudentClasses_Suffix", "LEN([Suffix]) > 0");
                    table.ForeignKey(
                        name: "FK_StudentClasses_GradeLevels_GradeLevelId_InstitutionId",
                        columns: x => new { x.GradeLevelId, x.InstitutionId },
                        principalTable: "GradeLevels",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentClasses_Rooms_HomeRoomId_InstitutionId",
                        columns: x => new { x.HomeRoomId, x.InstitutionId },
                        principalTable: "Rooms",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentClasses_SchoolYears_SchoolYearId_InstitutionId",
                        columns: x => new { x.SchoolYearId, x.InstitutionId },
                        principalTable: "SchoolYears",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentClasses_Shifts_ShiftId_SchoolYearId_InstitutionId",
                        columns: x => new { x.ShiftId, x.SchoolYearId, x.InstitutionId },
                        principalTable: "Shifts",
                        principalColumns: new[] { "Id", "SchoolYearId", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentClasses_Specializations_SpecializationId_InstitutionId",
                        columns: x => new { x.SpecializationId, x.InstitutionId },
                        principalTable: "Specializations",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentClasses_StudentClasses_PreviousYearClassId_InstitutionId",
                        columns: x => new { x.PreviousYearClassId, x.InstitutionId },
                        principalTable: "StudentClasses",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentClasses_StudyRegimes_StudyRegimeId_InstitutionId",
                        columns: x => new { x.StudyRegimeId, x.InstitutionId },
                        principalTable: "StudyRegimes",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentClasses_Subjects_IntensiveSubjectId_InstitutionId",
                        columns: x => new { x.IntensiveSubjectId, x.InstitutionId },
                        principalTable: "Subjects",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentClasses_TeacherInstitutions_FormTeacherInstitutionId_InstitutionId",
                        columns: x => new { x.FormTeacherInstitutionId, x.InstitutionId },
                        principalTable: "TeacherInstitutions",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StudentGroupSets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    StudentClassId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CoversWholeClass = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentGroupSets", x => x.Id);
                    table.UniqueConstraint("AK_StudentGroupSets_Id_InstitutionId", x => new { x.Id, x.InstitutionId });
                    table.UniqueConstraint("AK_StudentGroupSets_Id_StudentClassId_InstitutionId", x => new { x.Id, x.StudentClassId, x.InstitutionId });
                    table.ForeignKey(
                        name: "FK_StudentGroupSets_StudentClasses_StudentClassId_InstitutionId",
                        columns: x => new { x.StudentClassId, x.InstitutionId },
                        principalTable: "StudentClasses",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StudentGroups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    StudentGroupSetId = table.Column<int>(type: "int", nullable: false),
                    StudentClassId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    StudentCount = table.Column<short>(type: "smallint", nullable: false),
                    SubjectId = table.Column<int>(type: "int", nullable: true),
                    Color = table.Column<string>(type: "char(7)", unicode: false, fixedLength: true, maxLength: 7, nullable: false),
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
                    table.PrimaryKey("PK_StudentGroups", x => x.Id);
                    table.UniqueConstraint("AK_StudentGroups_Id_StudentClassId", x => new { x.Id, x.StudentClassId });
                    table.CheckConstraint("CK_StudentGroups_Color", "[Color] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'");
                    table.CheckConstraint("CK_StudentGroups_DisplayOrder", "[DisplayOrder] BETWEEN 0 AND 9999");
                    table.CheckConstraint("CK_StudentGroups_StudentCount", "[StudentCount] BETWEEN 0 AND 999");
                    table.ForeignKey(
                        name: "FK_StudentGroups_StudentGroupSets_StudentGroupSetId_StudentClassId_InstitutionId",
                        columns: x => new { x.StudentGroupSetId, x.StudentClassId, x.InstitutionId },
                        principalTable: "StudentGroupSets",
                        principalColumns: new[] { "Id", "StudentClassId", "InstitutionId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StudentGroups_Subjects_SubjectId_InstitutionId",
                        columns: x => new { x.SubjectId, x.InstitutionId },
                        principalTable: "Subjects",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StudentGroupSetSubjects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    StudentGroupSetId = table.Column<int>(type: "int", nullable: false),
                    SubjectId = table.Column<int>(type: "int", nullable: false),
                    ActivityTypeId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentGroupSetSubjects", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentGroupSetSubjects_ActivityTypes_ActivityTypeId",
                        column: x => x.ActivityTypeId,
                        principalTable: "ActivityTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentGroupSetSubjects_StudentGroupSets_StudentGroupSetId_InstitutionId",
                        columns: x => new { x.StudentGroupSetId, x.InstitutionId },
                        principalTable: "StudentGroupSets",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StudentGroupSetSubjects_SubjectActivityTypes_SubjectId_ActivityTypeId",
                        columns: x => new { x.SubjectId, x.ActivityTypeId },
                        principalTable: "SubjectActivityTypes",
                        principalColumns: new[] { "SubjectId", "ActivityTypeId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StudentGroupSetSubjects_Subjects_SubjectId_InstitutionId",
                        columns: x => new { x.SubjectId, x.InstitutionId },
                        principalTable: "Subjects",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StudentClasses_FormTeacherInstitutionId_InstitutionId",
                table: "StudentClasses",
                columns: new[] { "FormTeacherInstitutionId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentClasses_GradeLevelId_InstitutionId",
                table: "StudentClasses",
                columns: new[] { "GradeLevelId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentClasses_HomeRoomId_InstitutionId",
                table: "StudentClasses",
                columns: new[] { "HomeRoomId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentClasses_IntensiveSubjectId_InstitutionId",
                table: "StudentClasses",
                columns: new[] { "IntensiveSubjectId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentClasses_PreviousYearClassId_InstitutionId",
                table: "StudentClasses",
                columns: new[] { "PreviousYearClassId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentClasses_SchoolYearId_GradeLevelId_Suffix",
                table: "StudentClasses",
                columns: new[] { "SchoolYearId", "GradeLevelId", "Suffix" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentClasses_SchoolYearId_InstitutionId",
                table: "StudentClasses",
                columns: new[] { "SchoolYearId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentClasses_ShiftId_SchoolYearId_InstitutionId",
                table: "StudentClasses",
                columns: new[] { "ShiftId", "SchoolYearId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentClasses_SpecializationId_InstitutionId",
                table: "StudentClasses",
                columns: new[] { "SpecializationId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentClasses_StudyRegimeId_InstitutionId",
                table: "StudentClasses",
                columns: new[] { "StudyRegimeId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "UX_StudentClasses_PreviousYearClass",
                table: "StudentClasses",
                column: "PreviousYearClassId",
                unique: true,
                filter: "[PreviousYearClassId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StudentGroups_StudentGroupSetId_Code",
                table: "StudentGroups",
                columns: new[] { "StudentGroupSetId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentGroups_StudentGroupSetId_StudentClassId_InstitutionId",
                table: "StudentGroups",
                columns: new[] { "StudentGroupSetId", "StudentClassId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentGroups_SubjectId_InstitutionId",
                table: "StudentGroups",
                columns: new[] { "SubjectId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentGroupSets_StudentClassId_InstitutionId",
                table: "StudentGroupSets",
                columns: new[] { "StudentClassId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentGroupSets_StudentClassId_Name",
                table: "StudentGroupSets",
                columns: new[] { "StudentClassId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentGroupSetSubjects_ActivityTypeId",
                table: "StudentGroupSetSubjects",
                column: "ActivityTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentGroupSetSubjects_StudentGroupSetId_InstitutionId",
                table: "StudentGroupSetSubjects",
                columns: new[] { "StudentGroupSetId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentGroupSetSubjects_SubjectId_ActivityTypeId",
                table: "StudentGroupSetSubjects",
                columns: new[] { "SubjectId", "ActivityTypeId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentGroupSetSubjects_SubjectId_InstitutionId",
                table: "StudentGroupSetSubjects",
                columns: new[] { "SubjectId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "UX_StudentGroupSetSubjects_Set_Subject_Activity",
                table: "StudentGroupSetSubjects",
                columns: new[] { "StudentGroupSetId", "SubjectId", "ActivityTypeId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StudentGroups");

            migrationBuilder.DropTable(
                name: "StudentGroupSetSubjects");

            migrationBuilder.DropTable(
                name: "StudentGroupSets");

            migrationBuilder.DropTable(
                name: "StudentClasses");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Rooms_Id_InstitutionId",
                table: "Rooms");
        }
    }
}
