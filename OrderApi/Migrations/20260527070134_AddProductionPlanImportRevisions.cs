using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddProductionPlanImportRevisions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProductionPlanImportRevisions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProductionPlanImportId = table.Column<int>(type: "integer", nullable: false),
                    RevisionNo = table.Column<int>(type: "integer", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Remark = table.Column<string>(type: "text", nullable: true),
                    ChangeCount = table.Column<int>(type: "integer", nullable: false),
                    IsCurrent = table.Column<bool>(type: "boolean", nullable: false),
                    FileName = table.Column<string>(type: "text", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    StartEnd = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalItems = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductionPlanImportRevisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductionPlanImportRevisions_ProductionPlanImports_Product~",
                        column: x => x.ProductionPlanImportId,
                        principalTable: "ProductionPlanImports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionPlanImportRevisions_IsCurrent",
                table: "ProductionPlanImportRevisions",
                column: "IsCurrent");

            migrationBuilder.CreateIndex(
                name: "IX_ProductionPlanImportRevisions_ProductionPlanImportId",
                table: "ProductionPlanImportRevisions",
                column: "ProductionPlanImportId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductionPlanImportRevisions_ProductionPlanImportId_Revisi~",
                table: "ProductionPlanImportRevisions",
                columns: new[] { "ProductionPlanImportId", "RevisionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductionPlanImportRevisions_UpdatedAt",
                table: "ProductionPlanImportRevisions",
                column: "UpdatedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductionPlanImportRevisions");
        }
    }
}
