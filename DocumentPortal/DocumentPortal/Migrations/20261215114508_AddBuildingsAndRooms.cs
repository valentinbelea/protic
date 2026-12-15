using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace DocumentPortal.Migrations
{
    /// <inheritdoc />
    public partial class AddBuildingsAndRooms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Buildings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Address = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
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
                    table.PrimaryKey("PK_Buildings", x => x.Id);
                    table.UniqueConstraint("AK_Buildings_Id_InstitutionId", x => new { x.Id, x.InstitutionId });
                    table.ForeignKey(
                        name: "FK_Buildings_Institutions_InstitutionId",
                        column: x => x.InstitutionId,
                        principalTable: "Institutions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RoomTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<int>(type: "int", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Color = table.Column<string>(type: "char(7)", unicode: false, fixedLength: true, maxLength: 7, nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomTypes", x => x.Id);
                    table.CheckConstraint("CK_RoomTypes_Color", "[Color] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'");
                    table.CheckConstraint("CK_RoomTypes_Scope", "([IsSystem] = 1 AND [InstitutionId] IS NULL) OR ([IsSystem] = 0 AND [InstitutionId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_RoomTypes_Institutions_InstitutionId",
                        column: x => x.InstitutionId,
                        principalTable: "Institutions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BuildingDistances",
                columns: table => new
                {
                    BuildingAId = table.Column<int>(type: "int", nullable: false),
                    BuildingBId = table.Column<int>(type: "int", nullable: false),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    TravelMinutes = table.Column<short>(type: "smallint", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BuildingDistances", x => new { x.BuildingAId, x.BuildingBId });
                    table.CheckConstraint("CK_BuildingDistances_Minutes", "[TravelMinutes] BETWEEN 0 AND 240");
                    table.CheckConstraint("CK_BuildingDistances_Order", "[BuildingAId] < [BuildingBId]");
                    table.ForeignKey(
                        name: "FK_BuildingDistances_Buildings_BuildingAId_InstitutionId",
                        columns: x => new { x.BuildingAId, x.InstitutionId },
                        principalTable: "Buildings",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BuildingDistances_Buildings_BuildingBId_InstitutionId",
                        columns: x => new { x.BuildingBId, x.InstitutionId },
                        principalTable: "Buildings",
                        principalColumns: new[] { "Id", "InstitutionId" });
                });

            migrationBuilder.CreateTable(
                name: "Rooms",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RoomTypeId = table.Column<int>(type: "int", nullable: false),
                    Capacity = table.Column<short>(type: "smallint", nullable: false),
                    EquippedSeats = table.Column<short>(type: "smallint", nullable: true),
                    BuildingId = table.Column<int>(type: "int", nullable: true),
                    Floor = table.Column<short>(type: "smallint", nullable: true),
                    MaxConcurrentActivities = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)1),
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
                    table.PrimaryKey("PK_Rooms", x => x.Id);
                    table.CheckConstraint("CK_Rooms_Capacity", "[Capacity] BETWEEN 1 AND 2000");
                    table.CheckConstraint("CK_Rooms_EquippedSeats", "[EquippedSeats] IS NULL OR ([EquippedSeats] >= 0 AND [EquippedSeats] <= [Capacity])");
                    table.CheckConstraint("CK_Rooms_Floor", "[Floor] IS NULL OR [Floor] BETWEEN -10 AND 200");
                    table.CheckConstraint("CK_Rooms_MaxConcurrent", "[MaxConcurrentActivities] BETWEEN 1 AND 50");
                    table.ForeignKey(
                        name: "FK_Rooms_Buildings_BuildingId_InstitutionId",
                        columns: x => new { x.BuildingId, x.InstitutionId },
                        principalTable: "Buildings",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Rooms_Institutions_InstitutionId",
                        column: x => x.InstitutionId,
                        principalTable: "Institutions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Rooms_RoomTypes_RoomTypeId",
                        column: x => x.RoomTypeId,
                        principalTable: "RoomTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "RoomTypes",
                columns: new[] { "Id", "Code", "Color", "CreatedAt", "CreatedByUserId", "Description", "InstitutionId", "IsActive", "IsSystem", "Name", "UpdatedAt", "UpdatedByUserId" },
                values: new object[,]
                {
                    { 1, "GENERAL", "#DCE8FB", new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, true, true, "Sală de clasă", null, null },
                    { 2, "INFO", "#D6F0EE", new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, true, true, "Laborator informatică", null, null },
                    { 3, "CHIM", "#F6DCEB", new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, true, true, "Laborator chimie", null, null },
                    { 4, "FIZ", "#E4DDF7", new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, true, true, "Laborator fizică", null, null },
                    { 5, "BIO", "#DDF1D9", new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, true, true, "Laborator biologie", null, null },
                    { 6, "SPORT", "#FFE2C7", new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, true, true, "Sală de sport", null, null },
                    { 7, "TEREN", "#E8F3C9", new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, true, true, "Teren de sport", null, null },
                    { 8, "MULTI", "#FFF1B8", new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, true, true, "Sală multifuncțională", null, null },
                    { 9, "ATELIER", "#EBDCCB", new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, true, true, "Atelier", null, null },
                    { 10, "AMF", "#F8D7D3", new DateTime(2026, 12, 15, 0, 0, 0, 0, DateTimeKind.Utc), null, null, null, true, true, "Amfiteatru", null, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_BuildingDistances_BuildingAId_InstitutionId",
                table: "BuildingDistances",
                columns: new[] { "BuildingAId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_BuildingDistances_BuildingBId_InstitutionId",
                table: "BuildingDistances",
                columns: new[] { "BuildingBId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_BuildingDistances_InstitutionId",
                table: "BuildingDistances",
                column: "InstitutionId");

            migrationBuilder.CreateIndex(
                name: "IX_Buildings_InstitutionId_Code",
                table: "Buildings",
                columns: new[] { "InstitutionId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Buildings_InstitutionId_Name",
                table: "Buildings",
                columns: new[] { "InstitutionId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_BuildingId_InstitutionId",
                table: "Rooms",
                columns: new[] { "BuildingId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_InstitutionId_Code",
                table: "Rooms",
                columns: new[] { "InstitutionId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_RoomTypeId",
                table: "Rooms",
                column: "RoomTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_RoomTypes_InstitutionId_Code",
                table: "RoomTypes",
                columns: new[] { "InstitutionId", "Code" },
                unique: true,
                filter: "[InstitutionId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_RoomTypes_SystemCode",
                table: "RoomTypes",
                column: "Code",
                unique: true,
                filter: "[InstitutionId] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BuildingDistances");

            migrationBuilder.DropTable(
                name: "Rooms");

            migrationBuilder.DropTable(
                name: "Buildings");

            migrationBuilder.DropTable(
                name: "RoomTypes");
        }
    }
}
