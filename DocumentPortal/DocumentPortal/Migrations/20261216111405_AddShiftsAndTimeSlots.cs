using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocumentPortal.Migrations
{
    /// <inheritdoc />
    public partial class AddShiftsAndTimeSlots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Shifts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    SchoolYearId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time(0)", nullable: false),
                    LessonDurationMinutes = table.Column<byte>(type: "tinyint", nullable: false),
                    BreakDurationMinutes = table.Column<byte>(type: "tinyint", nullable: false),
                    MaxLessonsPerDay = table.Column<byte>(type: "tinyint", nullable: false),
                    Color = table.Column<string>(type: "char(7)", unicode: false, fixedLength: true, maxLength: 7, nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_Shifts", x => x.Id);
                    table.UniqueConstraint("AK_Shifts_Id_InstitutionId", x => new { x.Id, x.InstitutionId });
                    table.UniqueConstraint("AK_Shifts_Id_SchoolYearId_InstitutionId", x => new { x.Id, x.SchoolYearId, x.InstitutionId });
                    table.CheckConstraint("CK_Shifts_BreakDuration", "[BreakDurationMinutes] <= 180");
                    table.CheckConstraint("CK_Shifts_Color", "[Color] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'");
                    table.CheckConstraint("CK_Shifts_DisplayOrder", "[DisplayOrder] BETWEEN 0 AND 9999");
                    table.CheckConstraint("CK_Shifts_LessonDuration", "[LessonDurationMinutes] BETWEEN 1 AND 180");
                    table.CheckConstraint("CK_Shifts_MaxLessons", "[MaxLessonsPerDay] BETWEEN 1 AND 14");
                    table.ForeignKey(
                        name: "FK_Shifts_SchoolYears_SchoolYearId_InstitutionId",
                        columns: x => new { x.SchoolYearId, x.InstitutionId },
                        principalTable: "SchoolYears",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ShiftBreaks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    ShiftId = table.Column<int>(type: "int", nullable: false),
                    AfterLessonNo = table.Column<byte>(type: "tinyint", nullable: false),
                    DurationMinutes = table.Column<byte>(type: "tinyint", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShiftBreaks", x => x.Id);
                    table.CheckConstraint("CK_ShiftBreaks_AfterLessonNo", "[AfterLessonNo] BETWEEN 1 AND 13");
                    table.CheckConstraint("CK_ShiftBreaks_Duration", "[DurationMinutes] <= 180");
                    table.ForeignKey(
                        name: "FK_ShiftBreaks_Shifts_ShiftId_InstitutionId",
                        columns: x => new { x.ShiftId, x.InstitutionId },
                        principalTable: "Shifts",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ShiftGradeLevels",
                columns: table => new
                {
                    ShiftId = table.Column<int>(type: "int", nullable: false),
                    GradeLevelId = table.Column<int>(type: "int", nullable: false),
                    SchoolYearId = table.Column<int>(type: "int", nullable: false),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShiftGradeLevels", x => new { x.ShiftId, x.GradeLevelId });
                    table.ForeignKey(
                        name: "FK_ShiftGradeLevels_GradeLevels_GradeLevelId_InstitutionId",
                        columns: x => new { x.GradeLevelId, x.InstitutionId },
                        principalTable: "GradeLevels",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ShiftGradeLevels_Shifts_ShiftId_SchoolYearId_InstitutionId",
                        columns: x => new { x.ShiftId, x.SchoolYearId, x.InstitutionId },
                        principalTable: "Shifts",
                        principalColumns: new[] { "Id", "SchoolYearId", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TimeSlots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    ShiftId = table.Column<int>(type: "int", nullable: false),
                    DayOfWeek = table.Column<byte>(type: "tinyint", nullable: true),
                    LessonNo = table.Column<byte>(type: "tinyint", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time(0)", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time(0)", nullable: false),
                    IsManuallyEdited = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TimeSlots", x => x.Id);
                    table.CheckConstraint("CK_TimeSlots_DayOfWeek", "[DayOfWeek] IS NULL OR [DayOfWeek] BETWEEN 1 AND 7");
                    table.CheckConstraint("CK_TimeSlots_LessonNo", "[LessonNo] BETWEEN 1 AND 14");
                    table.CheckConstraint("CK_TimeSlots_Times", "[EndTime] > [StartTime]");
                    table.ForeignKey(
                        name: "FK_TimeSlots_Shifts_ShiftId_InstitutionId",
                        columns: x => new { x.ShiftId, x.InstitutionId },
                        principalTable: "Shifts",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ShiftBreaks_ShiftId_AfterLessonNo",
                table: "ShiftBreaks",
                columns: new[] { "ShiftId", "AfterLessonNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ShiftBreaks_ShiftId_InstitutionId",
                table: "ShiftBreaks",
                columns: new[] { "ShiftId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_ShiftGradeLevels_GradeLevelId_InstitutionId",
                table: "ShiftGradeLevels",
                columns: new[] { "GradeLevelId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_ShiftGradeLevels_ShiftId_SchoolYearId_InstitutionId",
                table: "ShiftGradeLevels",
                columns: new[] { "ShiftId", "SchoolYearId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "UX_ShiftGradeLevels_Year_Level",
                table: "ShiftGradeLevels",
                columns: new[] { "SchoolYearId", "GradeLevelId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Shifts_SchoolYearId_Code",
                table: "Shifts",
                columns: new[] { "SchoolYearId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Shifts_SchoolYearId_InstitutionId",
                table: "Shifts",
                columns: new[] { "SchoolYearId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_Shifts_SchoolYearId_Name",
                table: "Shifts",
                columns: new[] { "SchoolYearId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TimeSlots_ShiftId_InstitutionId",
                table: "TimeSlots",
                columns: new[] { "ShiftId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "UX_TimeSlots_Shift_Day_Lesson",
                table: "TimeSlots",
                columns: new[] { "ShiftId", "DayOfWeek", "LessonNo" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ShiftBreaks");

            migrationBuilder.DropTable(
                name: "ShiftGradeLevels");

            migrationBuilder.DropTable(
                name: "TimeSlots");

            migrationBuilder.DropTable(
                name: "Shifts");
        }
    }
}
