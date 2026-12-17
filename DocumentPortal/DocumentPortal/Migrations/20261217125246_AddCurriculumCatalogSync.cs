using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocumentPortal.Migrations
{
    /// <inheritdoc />
    public partial class AddCurriculumCatalogSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_CurriculumTemplateReferenceTotals_Scope",
                table: "CurriculumTemplateReferenceTotals");

            migrationBuilder.AddColumn<DateTime>(
                name: "ContentVerifiedAt",
                table: "CurriculumTemplates",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ContentVerifiedByUserId",
                table: "CurriculumTemplates",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceContentHash",
                table: "CurriculumTemplates",
                type: "char(64)",
                unicode: false,
                fixedLength: true,
                maxLength: 64,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ContentVerifiedAt",
                table: "CurriculumTemplates");

            migrationBuilder.DropColumn(
                name: "ContentVerifiedByUserId",
                table: "CurriculumTemplates");

            migrationBuilder.DropColumn(
                name: "SourceContentHash",
                table: "CurriculumTemplates");

            // The old constraint allowed no area x component reference totals: those are removed before it is restored.
            migrationBuilder.Sql("DELETE FROM [CurriculumTemplateReferenceTotals] WHERE [CurriculumComponentId] IS NOT NULL AND [CurriculumAreaId] IS NOT NULL;");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CurriculumTemplateReferenceTotals_Scope",
                table: "CurriculumTemplateReferenceTotals",
                sql: "[CurriculumComponentId] IS NULL OR [CurriculumAreaId] IS NULL");
        }
    }
}
