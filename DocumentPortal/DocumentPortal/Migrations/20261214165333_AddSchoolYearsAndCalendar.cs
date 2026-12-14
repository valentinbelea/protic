using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocumentPortal.Migrations
{
    /// <inheritdoc />
    public partial class AddSchoolYearsAndCalendar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SchoolYears",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    IsCurrent = table.Column<bool>(type: "bit", nullable: false),
                    WorkingDaysMask = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)31),
                    WeekMode = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    WeekAReferenceDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    CopiedFromSchoolYearId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SchoolYears", x => x.Id);
                    table.UniqueConstraint("AK_SchoolYears_Id_InstitutionId", x => new { x.Id, x.InstitutionId });
                    table.CheckConstraint("CK_SchoolYears_ClosedNotCurrent", "NOT ([IsCurrent] = 1 AND [Status] = 2)");
                    table.CheckConstraint("CK_SchoolYears_CopiedFrom", "[CopiedFromSchoolYearId] IS NULL OR [CopiedFromSchoolYearId] <> [Id]");
                    table.CheckConstraint("CK_SchoolYears_Dates", "[EndDate] > [StartDate]");
                    table.CheckConstraint("CK_SchoolYears_Status", "[Status] IN (0, 1, 2)");
                    table.CheckConstraint("CK_SchoolYears_WeekMode", "[WeekMode] = 0 OR ([WeekMode] = 1 AND [WeekAReferenceDate] IS NOT NULL)");
                    table.CheckConstraint("CK_SchoolYears_WorkingDays", "[WorkingDaysMask] BETWEEN 1 AND 127");
                    table.ForeignKey(
                        name: "FK_SchoolYears_Institutions_InstitutionId",
                        column: x => x.InstitutionId,
                        principalTable: "Institutions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SchoolYears_SchoolYears_CopiedFromSchoolYearId",
                        column: x => x.CopiedFromSchoolYearId,
                        principalTable: "SchoolYears",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CalendarPeriods",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    SchoolYearId = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<byte>(type: "tinyint", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    HasRegularClasses = table.Column<bool>(type: "bit", nullable: false),
                    ActsAsDayOfWeek = table.Column<byte>(type: "tinyint", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CalendarPeriods", x => x.Id);
                    table.CheckConstraint("CK_CalendarPeriods_Dates", "[EndDate] >= [StartDate]");
                    table.CheckConstraint("CK_CalendarPeriods_NoClasses", "[Type] NOT IN (2, 3, 10) OR [HasRegularClasses] = 0");
                    table.CheckConstraint("CK_CalendarPeriods_Recovery", "([Type] = 8 AND [ActsAsDayOfWeek] BETWEEN 1 AND 7 AND [HasRegularClasses] = 1 AND [StartDate] = [EndDate]) OR ([Type] <> 8 AND [ActsAsDayOfWeek] IS NULL)");
                    table.CheckConstraint("CK_CalendarPeriods_Type", "[Type] BETWEEN 1 AND 10");
                    table.ForeignKey(
                        name: "FK_CalendarPeriods_SchoolYears_SchoolYearId_InstitutionId",
                        columns: x => new { x.SchoolYearId, x.InstitutionId },
                        principalTable: "SchoolYears",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CalendarPeriods_SchoolYearId_InstitutionId",
                table: "CalendarPeriods",
                columns: new[] { "SchoolYearId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_CalendarPeriods_SchoolYearId_StartDate",
                table: "CalendarPeriods",
                columns: new[] { "SchoolYearId", "StartDate" });

            migrationBuilder.CreateIndex(
                name: "IX_SchoolYears_CopiedFromSchoolYearId",
                table: "SchoolYears",
                column: "CopiedFromSchoolYearId");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolYears_InstitutionId_Name",
                table: "SchoolYears",
                columns: new[] { "InstitutionId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SchoolYears_InstitutionId_StartDate",
                table: "SchoolYears",
                columns: new[] { "InstitutionId", "StartDate" });

            migrationBuilder.CreateIndex(
                name: "UX_SchoolYears_InstitutionId_Current",
                table: "SchoolYears",
                column: "InstitutionId",
                unique: true,
                filter: "[IsCurrent] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CalendarPeriods");

            migrationBuilder.DropTable(
                name: "SchoolYears");
        }
    }
}
