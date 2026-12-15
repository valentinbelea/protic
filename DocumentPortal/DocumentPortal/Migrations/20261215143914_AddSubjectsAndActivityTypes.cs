using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace DocumentPortal.Migrations
{
    /// <inheritdoc />
    public partial class AddSubjectsAndActivityTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ActivityTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<int>(type: "int", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Abbreviation = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ActivityTypes", x => x.Id);
                    table.CheckConstraint("CK_ActivityTypes_DisplayOrder", "[DisplayOrder] BETWEEN 0 AND 9999");
                    table.CheckConstraint("CK_ActivityTypes_Scope", "([IsSystem] = 1 AND [InstitutionId] IS NULL) OR ([IsSystem] = 0 AND [InstitutionId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ActivityTypes_Institutions_InstitutionId",
                        column: x => x.InstitutionId,
                        principalTable: "Institutions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Subjects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Abbreviation = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DifficultyLevel = table.Column<byte>(type: "tinyint", nullable: false),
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
                    table.PrimaryKey("PK_Subjects", x => x.Id);
                    table.UniqueConstraint("AK_Subjects_Id_InstitutionId", x => new { x.Id, x.InstitutionId });
                    table.CheckConstraint("CK_Subjects_Color", "[Color] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'");
                    table.CheckConstraint("CK_Subjects_Difficulty", "[DifficultyLevel] BETWEEN 1 AND 3");
                    table.CheckConstraint("CK_Subjects_DisplayOrder", "[DisplayOrder] BETWEEN 0 AND 9999");
                    table.ForeignKey(
                        name: "FK_Subjects_Institutions_InstitutionId",
                        column: x => x.InstitutionId,
                        principalTable: "Institutions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubjectActivityTypes",
                columns: table => new
                {
                    SubjectId = table.Column<int>(type: "int", nullable: false),
                    ActivityTypeId = table.Column<int>(type: "int", nullable: false),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubjectActivityTypes", x => new { x.SubjectId, x.ActivityTypeId });
                    table.ForeignKey(
                        name: "FK_SubjectActivityTypes_ActivityTypes_ActivityTypeId",
                        column: x => x.ActivityTypeId,
                        principalTable: "ActivityTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubjectActivityTypes_Subjects_SubjectId_InstitutionId",
                        columns: x => new { x.SubjectId, x.InstitutionId },
                        principalTable: "Subjects",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SubjectRoomRequirements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    SubjectId = table.Column<int>(type: "int", nullable: false),
                    ActivityTypeId = table.Column<int>(type: "int", nullable: true),
                    RoomTypeId = table.Column<int>(type: "int", nullable: false),
                    Level = table.Column<byte>(type: "tinyint", nullable: false),
                    RequiresEquippedSeat = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubjectRoomRequirements", x => x.Id);
                    table.CheckConstraint("CK_SubjectRoomRequirements_Level", "[Level] BETWEEN 1 AND 3");
                    table.ForeignKey(
                        name: "FK_SubjectRoomRequirements_RoomTypes_RoomTypeId",
                        column: x => x.RoomTypeId,
                        principalTable: "RoomTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubjectRoomRequirements_SubjectActivityTypes_SubjectId_ActivityTypeId",
                        columns: x => new { x.SubjectId, x.ActivityTypeId },
                        principalTable: "SubjectActivityTypes",
                        principalColumns: new[] { "SubjectId", "ActivityTypeId" });
                    table.ForeignKey(
                        name: "FK_SubjectRoomRequirements_Subjects_SubjectId_InstitutionId",
                        columns: x => new { x.SubjectId, x.InstitutionId },
                        principalTable: "Subjects",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "ActivityTypes",
                columns: new[] { "Id", "Abbreviation", "Code", "CreatedAt", "CreatedByUserId", "Description", "DisplayOrder", "InstitutionId", "IsActive", "IsSystem", "Name", "UpdatedAt", "UpdatedByUserId" },
                values: new object[,]
                {
                    { 1, "T", "THEORY", new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 10, null, true, true, "Teorie", null, null },
                    { 2, "Lab", "LAB", new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 20, null, true, true, "Laborator", null, null },
                    { 3, "Pr", "PRACTICE", new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 30, null, true, true, "Practică", null, null },
                    { 4, "Sem", "SEMINAR", new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 40, null, true, true, "Seminar", null, null },
                    { 5, "At", "WORKSHOP", new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 50, null, true, true, "Atelier", null, null },
                    { 6, "Proi", "PROJECT", new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc), null, null, 60, null, true, true, "Proiect", null, null }
                });

            migrationBuilder.CreateIndex(
                name: "UX_ActivityTypes_InstitutionId_Code",
                table: "ActivityTypes",
                columns: new[] { "InstitutionId", "Code" },
                unique: true,
                filter: "[InstitutionId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_ActivityTypes_SystemCode",
                table: "ActivityTypes",
                column: "Code",
                unique: true,
                filter: "[InstitutionId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SubjectActivityTypes_ActivityTypeId",
                table: "SubjectActivityTypes",
                column: "ActivityTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_SubjectActivityTypes_SubjectId_InstitutionId",
                table: "SubjectActivityTypes",
                columns: new[] { "SubjectId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubjectRoomRequirements_RoomTypeId",
                table: "SubjectRoomRequirements",
                column: "RoomTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_SubjectRoomRequirements_SubjectId_InstitutionId",
                table: "SubjectRoomRequirements",
                columns: new[] { "SubjectId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "UX_SubjectRoomRequirements_Activity",
                table: "SubjectRoomRequirements",
                columns: new[] { "SubjectId", "ActivityTypeId", "RoomTypeId" },
                unique: true,
                filter: "[ActivityTypeId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_SubjectRoomRequirements_General",
                table: "SubjectRoomRequirements",
                columns: new[] { "SubjectId", "RoomTypeId" },
                unique: true,
                filter: "[ActivityTypeId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Subjects_InstitutionId_Code",
                table: "Subjects",
                columns: new[] { "InstitutionId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Subjects_InstitutionId_Name",
                table: "Subjects",
                columns: new[] { "InstitutionId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SubjectRoomRequirements");

            migrationBuilder.DropTable(
                name: "SubjectActivityTypes");

            migrationBuilder.DropTable(
                name: "ActivityTypes");

            migrationBuilder.DropTable(
                name: "Subjects");
        }
    }
}
