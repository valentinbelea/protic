using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocumentPortal.Migrations
{
    /// <inheritdoc />
    public partial class AddEducationStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EducationCycles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    GradeFrom = table.Column<byte>(type: "tinyint", nullable: false),
                    GradeTo = table.Column<byte>(type: "tinyint", nullable: false),
                    Color = table.Column<string>(type: "char(7)", unicode: false, fixedLength: true, maxLength: 7, nullable: false),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_EducationCycles", x => x.Id);
                    table.UniqueConstraint("AK_EducationCycles_Id_InstitutionId", x => new { x.Id, x.InstitutionId });
                    table.CheckConstraint("CK_EducationCycles_Color", "[Color] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'");
                    table.CheckConstraint("CK_EducationCycles_DisplayOrder", "[DisplayOrder] BETWEEN 0 AND 9999");
                    table.CheckConstraint("CK_EducationCycles_Grades", "[GradeFrom] >= 0 AND [GradeTo] <= 14 AND [GradeFrom] <= [GradeTo]");
                    table.ForeignKey(
                        name: "FK_EducationCycles_Institutions_InstitutionId",
                        column: x => x.InstitutionId,
                        principalTable: "Institutions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EducationTracks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_EducationTracks", x => x.Id);
                    table.UniqueConstraint("AK_EducationTracks_Id_InstitutionId", x => new { x.Id, x.InstitutionId });
                    table.CheckConstraint("CK_EducationTracks_DisplayOrder", "[DisplayOrder] BETWEEN 0 AND 9999");
                    table.ForeignKey(
                        name: "FK_EducationTracks_Institutions_InstitutionId",
                        column: x => x.InstitutionId,
                        principalTable: "Institutions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StudyRegimes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_StudyRegimes", x => x.Id);
                    table.UniqueConstraint("AK_StudyRegimes_Id_InstitutionId", x => new { x.Id, x.InstitutionId });
                    table.CheckConstraint("CK_StudyRegimes_DisplayOrder", "[DisplayOrder] BETWEEN 0 AND 9999");
                    table.ForeignKey(
                        name: "FK_StudyRegimes_Institutions_InstitutionId",
                        column: x => x.InstitutionId,
                        principalTable: "Institutions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GradeLevels",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EducationCycleId = table.Column<int>(type: "int", nullable: false),
                    GradeNumber = table.Column<byte>(type: "tinyint", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ShortName = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_GradeLevels", x => x.Id);
                    table.UniqueConstraint("AK_GradeLevels_Id_InstitutionId", x => new { x.Id, x.InstitutionId });
                    table.CheckConstraint("CK_GradeLevels_DisplayOrder", "[DisplayOrder] BETWEEN 0 AND 9999");
                    table.CheckConstraint("CK_GradeLevels_GradeNumber", "[GradeNumber] BETWEEN 0 AND 14");
                    table.ForeignKey(
                        name: "FK_GradeLevels_EducationCycles_EducationCycleId_InstitutionId",
                        columns: x => new { x.EducationCycleId, x.InstitutionId },
                        principalTable: "EducationCycles",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EducationTrackCycles",
                columns: table => new
                {
                    EducationTrackId = table.Column<int>(type: "int", nullable: false),
                    EducationCycleId = table.Column<int>(type: "int", nullable: false),
                    InstitutionId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EducationTrackCycles", x => new { x.EducationTrackId, x.EducationCycleId });
                    table.ForeignKey(
                        name: "FK_EducationTrackCycles_EducationCycles_EducationCycleId_InstitutionId",
                        columns: x => new { x.EducationCycleId, x.InstitutionId },
                        principalTable: "EducationCycles",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EducationTrackCycles_EducationTracks_EducationTrackId_InstitutionId",
                        columns: x => new { x.EducationTrackId, x.InstitutionId },
                        principalTable: "EducationTracks",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Profiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EducationTrackId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_Profiles", x => x.Id);
                    table.UniqueConstraint("AK_Profiles_Id_InstitutionId", x => new { x.Id, x.InstitutionId });
                    table.CheckConstraint("CK_Profiles_DisplayOrder", "[DisplayOrder] BETWEEN 0 AND 9999");
                    table.ForeignKey(
                        name: "FK_Profiles_EducationTracks_EducationTrackId_InstitutionId",
                        columns: x => new { x.EducationTrackId, x.InstitutionId },
                        principalTable: "EducationTracks",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Specializations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProfileId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ShortName = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    InstitutionId = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_Specializations", x => x.Id);
                    table.UniqueConstraint("AK_Specializations_Id_InstitutionId", x => new { x.Id, x.InstitutionId });
                    table.CheckConstraint("CK_Specializations_DisplayOrder", "[DisplayOrder] BETWEEN 0 AND 9999");
                    table.ForeignKey(
                        name: "FK_Specializations_Profiles_ProfileId_InstitutionId",
                        columns: x => new { x.ProfileId, x.InstitutionId },
                        principalTable: "Profiles",
                        principalColumns: new[] { "Id", "InstitutionId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EducationCycles_InstitutionId_Code",
                table: "EducationCycles",
                columns: new[] { "InstitutionId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EducationCycles_InstitutionId_Name",
                table: "EducationCycles",
                columns: new[] { "InstitutionId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EducationTrackCycles_EducationCycleId_InstitutionId",
                table: "EducationTrackCycles",
                columns: new[] { "EducationCycleId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_EducationTrackCycles_EducationTrackId_InstitutionId",
                table: "EducationTrackCycles",
                columns: new[] { "EducationTrackId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_EducationTracks_InstitutionId_Code",
                table: "EducationTracks",
                columns: new[] { "InstitutionId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EducationTracks_InstitutionId_Name",
                table: "EducationTracks",
                columns: new[] { "InstitutionId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GradeLevels_EducationCycleId_GradeNumber",
                table: "GradeLevels",
                columns: new[] { "EducationCycleId", "GradeNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GradeLevels_EducationCycleId_InstitutionId",
                table: "GradeLevels",
                columns: new[] { "EducationCycleId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_Profiles_EducationTrackId_InstitutionId",
                table: "Profiles",
                columns: new[] { "EducationTrackId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_Profiles_EducationTrackId_Name",
                table: "Profiles",
                columns: new[] { "EducationTrackId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Profiles_InstitutionId_Code",
                table: "Profiles",
                columns: new[] { "InstitutionId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Specializations_InstitutionId_Code",
                table: "Specializations",
                columns: new[] { "InstitutionId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Specializations_ProfileId_InstitutionId",
                table: "Specializations",
                columns: new[] { "ProfileId", "InstitutionId" });

            migrationBuilder.CreateIndex(
                name: "IX_Specializations_ProfileId_Name",
                table: "Specializations",
                columns: new[] { "ProfileId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudyRegimes_InstitutionId_Code",
                table: "StudyRegimes",
                columns: new[] { "InstitutionId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudyRegimes_InstitutionId_Name",
                table: "StudyRegimes",
                columns: new[] { "InstitutionId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EducationTrackCycles");

            migrationBuilder.DropTable(
                name: "GradeLevels");

            migrationBuilder.DropTable(
                name: "Specializations");

            migrationBuilder.DropTable(
                name: "StudyRegimes");

            migrationBuilder.DropTable(
                name: "EducationCycles");

            migrationBuilder.DropTable(
                name: "Profiles");

            migrationBuilder.DropTable(
                name: "EducationTracks");
        }
    }
}
