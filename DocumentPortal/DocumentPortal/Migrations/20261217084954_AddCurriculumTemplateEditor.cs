using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocumentPortal.Migrations
{
    /// <inheritdoc />
    public partial class AddCurriculumTemplateEditor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_CurriculumTemplateItemHours_Any",
                table: "CurriculumTemplateItemHours");

            migrationBuilder.AddColumn<string>(
                name: "PositionCode",
                table: "CurriculumTemplateItems",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RowNumber",
                table: "CurriculumTemplateItems",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsNotApplicable",
                table: "CurriculumTemplateItemHours",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "MethodNotes",
                table: "CurriculumTemplateItemHours",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "CurriculumTemplateItemHours",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "Requirement",
                table: "CurriculumTemplateItemHours",
                type: "tinyint",
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "ValueKind",
                table: "CurriculumTemplateItemHours",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)1);

            // Existing data: the kind of each cell follows from its values; the lines of a subject (one per component)
            // become one row of the matrix. Duplicated lines (same subject, area, activity and component) get separate rows.
            // The data statements run through EXEC: in the SQL script they share a batch with the ALTER TABLE that adds
            // their columns, and SQL Server would refuse to compile them before the columns exist.
            migrationBuilder.Sql(@"EXEC(N'UPDATE [CurriculumTemplateItemHours]
SET [ValueKind] = CASE WHEN [MinWeeklyHours] IS NOT NULL OR [MaxWeeklyHours] IS NOT NULL THEN 2
                       WHEN [WeeklyHours] IS NULL AND [AnnualHours] IS NOT NULL THEN 3 ELSE 1 END;');");

            migrationBuilder.Sql(@"EXEC(N'WITH [x] AS (
    SELECT [Id], [CurriculumTemplateId], [StandardSubjectId], [SubjectId], [Label], [CurriculumAreaId], [ActivityTypeId],
           ROW_NUMBER() OVER (PARTITION BY [CurriculumTemplateId], [StandardSubjectId], [SubjectId], [Label], [CurriculumAreaId],
                                           [ActivityTypeId], [CurriculumComponentId] ORDER BY [DisplayOrder], [Id]) AS [Dup]
    FROM [CurriculumTemplateItems]),
[y] AS (
    SELECT [Id], DENSE_RANK() OVER (PARTITION BY [CurriculumTemplateId]
               ORDER BY ISNULL([StandardSubjectId], 0), ISNULL([SubjectId], 0), ISNULL([Label], N''''), ISNULL([CurriculumAreaId], 0),
                        ISNULL([ActivityTypeId], 0), [Dup]) AS [RowNumber]
    FROM [x])
UPDATE [i] SET [RowNumber] = [y].[RowNumber]
FROM [CurriculumTemplateItems] AS [i] JOIN [y] ON [y].[Id] = [i].[Id];');");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_CurriculumTemplateItemHours_Id_CurriculumTemplateId",
                table: "CurriculumTemplateItemHours",
                columns: new[] { "Id", "CurriculumTemplateId" });

            migrationBuilder.CreateTable(
                name: "CurriculumTemplateActivityHours",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CurriculumTemplateId = table.Column<int>(type: "int", nullable: false),
                    InstitutionId = table.Column<int>(type: "int", nullable: true),
                    CurriculumTemplateItemHoursId = table.Column<int>(type: "int", nullable: false),
                    ActivityTypeId = table.Column<int>(type: "int", nullable: false),
                    WeeklyHours = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CurriculumTemplateActivityHours", x => x.Id);
                    table.CheckConstraint("CK_CurriculumTemplateActivityHours_Institution", "[InstitutionId] IS NOT NULL");
                    table.CheckConstraint("CK_CurriculumTemplateActivityHours_Values", "[WeeklyHours] BETWEEN 0 AND 60");
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateActivityHours_ActivityTypes_ActivityTypeId",
                        column: x => x.ActivityTypeId,
                        principalTable: "ActivityTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateActivityHours_CurriculumTemplateItemHours_CurriculumTemplateItemHoursId_CurriculumTemplateId",
                        columns: x => new { x.CurriculumTemplateItemHoursId, x.CurriculumTemplateId },
                        principalTable: "CurriculumTemplateItemHours",
                        principalColumns: new[] { "Id", "CurriculumTemplateId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CurriculumTemplateAreas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CurriculumTemplateId = table.Column<int>(type: "int", nullable: false),
                    InstitutionId = table.Column<int>(type: "int", nullable: true),
                    CurriculumAreaId = table.Column<int>(type: "int", nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CurriculumTemplateAreas", x => x.Id);
                    table.CheckConstraint("CK_CurriculumTemplateAreas_DisplayOrder", "[DisplayOrder] BETWEEN 0 AND 9999");
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateAreas_CurriculumAreas_CurriculumAreaId",
                        column: x => x.CurriculumAreaId,
                        principalTable: "CurriculumAreas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateAreas_CurriculumTemplates_CurriculumTemplateId",
                        column: x => x.CurriculumTemplateId,
                        principalTable: "CurriculumTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CurriculumTemplateComponents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CurriculumTemplateId = table.Column<int>(type: "int", nullable: false),
                    InstitutionId = table.Column<int>(type: "int", nullable: true),
                    CurriculumComponentId = table.Column<int>(type: "int", nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CurriculumTemplateComponents", x => x.Id);
                    table.CheckConstraint("CK_CurriculumTemplateComponents_DisplayOrder", "[DisplayOrder] BETWEEN 0 AND 9999");
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateComponents_CurriculumComponents_CurriculumComponentId",
                        column: x => x.CurriculumComponentId,
                        principalTable: "CurriculumComponents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateComponents_CurriculumTemplates_CurriculumTemplateId",
                        column: x => x.CurriculumTemplateId,
                        principalTable: "CurriculumTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CurriculumTemplateReferenceTotals",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CurriculumTemplateId = table.Column<int>(type: "int", nullable: false),
                    InstitutionId = table.Column<int>(type: "int", nullable: true),
                    CurriculumTemplateGradeId = table.Column<int>(type: "int", nullable: false),
                    CurriculumComponentId = table.Column<int>(type: "int", nullable: true),
                    CurriculumAreaId = table.Column<int>(type: "int", nullable: true),
                    WeeklyHours = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    MinWeeklyHours = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    MaxWeeklyHours = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CurriculumTemplateReferenceTotals", x => x.Id);
                    table.CheckConstraint("CK_CurriculumTemplateReferenceTotals_Scope", "[CurriculumComponentId] IS NULL OR [CurriculumAreaId] IS NULL");
                    table.CheckConstraint("CK_CurriculumTemplateReferenceTotals_Values", "([WeeklyHours] IS NULL OR [WeeklyHours] BETWEEN 0 AND 60) AND ([MinWeeklyHours] IS NULL OR [MinWeeklyHours] BETWEEN 0 AND 60) AND ([MaxWeeklyHours] IS NULL OR [MaxWeeklyHours] BETWEEN 0 AND 60) AND ([MinWeeklyHours] IS NULL OR [MaxWeeklyHours] IS NULL OR [MinWeeklyHours] <= [MaxWeeklyHours]) AND ([WeeklyHours] IS NOT NULL OR [MinWeeklyHours] IS NOT NULL OR [MaxWeeklyHours] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateReferenceTotals_CurriculumAreas_CurriculumAreaId",
                        column: x => x.CurriculumAreaId,
                        principalTable: "CurriculumAreas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateReferenceTotals_CurriculumComponents_CurriculumComponentId",
                        column: x => x.CurriculumComponentId,
                        principalTable: "CurriculumComponents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateReferenceTotals_CurriculumTemplateGrades_CurriculumTemplateGradeId_CurriculumTemplateId",
                        columns: x => new { x.CurriculumTemplateGradeId, x.CurriculumTemplateId },
                        principalTable: "CurriculumTemplateGrades",
                        principalColumns: new[] { "Id", "CurriculumTemplateId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CurriculumTemplateReferenceTotals_CurriculumTemplates_CurriculumTemplateId",
                        column: x => x.CurriculumTemplateId,
                        principalTable: "CurriculumTemplates",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "UX_CurriculumTemplateItems_Row_Component",
                table: "CurriculumTemplateItems",
                columns: new[] { "CurriculumTemplateId", "RowNumber", "CurriculumComponentId" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_CurriculumTemplateItems_RowNumber",
                table: "CurriculumTemplateItems",
                sql: "[RowNumber] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CurriculumTemplateItemHours_Any",
                table: "CurriculumTemplateItemHours",
                sql: "[IsNotApplicable] = 1 OR [WeeklyHours] IS NOT NULL OR [MinWeeklyHours] IS NOT NULL OR [MaxWeeklyHours] IS NOT NULL OR [AnnualHours] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CurriculumTemplateItemHours_NotApplicable",
                table: "CurriculumTemplateItemHours",
                sql: "[IsNotApplicable] = 0 OR ([WeeklyHours] IS NULL AND [MinWeeklyHours] IS NULL AND [MaxWeeklyHours] IS NULL AND [AnnualHours] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CurriculumTemplateItemHours_Requirement",
                table: "CurriculumTemplateItemHours",
                sql: "[Requirement] IS NULL OR [Requirement] BETWEEN 1 AND 2");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CurriculumTemplateItemHours_ValueKind",
                table: "CurriculumTemplateItemHours",
                sql: "[ValueKind] BETWEEN 1 AND 3");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateActivityHours_ActivityTypeId",
                table: "CurriculumTemplateActivityHours",
                column: "ActivityTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateActivityHours_CurriculumTemplateItemHoursId_ActivityTypeId",
                table: "CurriculumTemplateActivityHours",
                columns: new[] { "CurriculumTemplateItemHoursId", "ActivityTypeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateActivityHours_CurriculumTemplateItemHoursId_CurriculumTemplateId",
                table: "CurriculumTemplateActivityHours",
                columns: new[] { "CurriculumTemplateItemHoursId", "CurriculumTemplateId" });

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateAreas_CurriculumAreaId",
                table: "CurriculumTemplateAreas",
                column: "CurriculumAreaId");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateAreas_CurriculumTemplateId_CurriculumAreaId",
                table: "CurriculumTemplateAreas",
                columns: new[] { "CurriculumTemplateId", "CurriculumAreaId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateComponents_CurriculumComponentId",
                table: "CurriculumTemplateComponents",
                column: "CurriculumComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateComponents_CurriculumTemplateId_CurriculumComponentId",
                table: "CurriculumTemplateComponents",
                columns: new[] { "CurriculumTemplateId", "CurriculumComponentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateReferenceTotals_CurriculumAreaId",
                table: "CurriculumTemplateReferenceTotals",
                column: "CurriculumAreaId");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateReferenceTotals_CurriculumComponentId",
                table: "CurriculumTemplateReferenceTotals",
                column: "CurriculumComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateReferenceTotals_CurriculumTemplateGradeId_CurriculumTemplateId",
                table: "CurriculumTemplateReferenceTotals",
                columns: new[] { "CurriculumTemplateGradeId", "CurriculumTemplateId" });

            migrationBuilder.CreateIndex(
                name: "IX_CurriculumTemplateReferenceTotals_CurriculumTemplateId",
                table: "CurriculumTemplateReferenceTotals",
                column: "CurriculumTemplateId");

            migrationBuilder.CreateIndex(
                name: "UX_CurriculumTemplateReferenceTotals_Scope",
                table: "CurriculumTemplateReferenceTotals",
                columns: new[] { "CurriculumTemplateGradeId", "CurriculumComponentId", "CurriculumAreaId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Cells marked "not applicable" have no hours: the previous schema cannot keep them.
            migrationBuilder.Sql(@"EXEC(N'DELETE FROM [CurriculumTemplateItemHours] WHERE [IsNotApplicable] = 1;');");

            migrationBuilder.DropTable(
                name: "CurriculumTemplateActivityHours");

            migrationBuilder.DropTable(
                name: "CurriculumTemplateAreas");

            migrationBuilder.DropTable(
                name: "CurriculumTemplateComponents");

            migrationBuilder.DropTable(
                name: "CurriculumTemplateReferenceTotals");

            migrationBuilder.DropIndex(
                name: "UX_CurriculumTemplateItems_Row_Component",
                table: "CurriculumTemplateItems");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CurriculumTemplateItems_RowNumber",
                table: "CurriculumTemplateItems");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_CurriculumTemplateItemHours_Id_CurriculumTemplateId",
                table: "CurriculumTemplateItemHours");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CurriculumTemplateItemHours_Any",
                table: "CurriculumTemplateItemHours");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CurriculumTemplateItemHours_NotApplicable",
                table: "CurriculumTemplateItemHours");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CurriculumTemplateItemHours_Requirement",
                table: "CurriculumTemplateItemHours");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CurriculumTemplateItemHours_ValueKind",
                table: "CurriculumTemplateItemHours");

            migrationBuilder.DropColumn(
                name: "PositionCode",
                table: "CurriculumTemplateItems");

            migrationBuilder.DropColumn(
                name: "RowNumber",
                table: "CurriculumTemplateItems");

            migrationBuilder.DropColumn(
                name: "IsNotApplicable",
                table: "CurriculumTemplateItemHours");

            migrationBuilder.DropColumn(
                name: "MethodNotes",
                table: "CurriculumTemplateItemHours");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "CurriculumTemplateItemHours");

            migrationBuilder.DropColumn(
                name: "Requirement",
                table: "CurriculumTemplateItemHours");

            migrationBuilder.DropColumn(
                name: "ValueKind",
                table: "CurriculumTemplateItemHours");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CurriculumTemplateItemHours_Any",
                table: "CurriculumTemplateItemHours",
                sql: "[WeeklyHours] IS NOT NULL OR [MinWeeklyHours] IS NOT NULL OR [MaxWeeklyHours] IS NOT NULL OR [AnnualHours] IS NOT NULL");
        }
    }
}
