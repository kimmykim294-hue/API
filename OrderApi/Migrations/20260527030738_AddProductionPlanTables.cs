using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddProductionPlanTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProductionPlanImports",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FileName = table.Column<string>(type: "text", nullable: false),
                    UploadedBy = table.Column<string>(type: "text", nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    StartEnd = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalItems = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductionPlanImports", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProductionPlanItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProductionPlanImportId = table.Column<int>(type: "integer", nullable: false),
                    Line = table.Column<string>(type: "text", nullable: false),
                    Model = table.Column<string>(type: "text", nullable: false),
                    WoNo = table.Column<string>(type: "text", nullable: false),
                    WorkOrderSortKey = table.Column<long>(type: "bigint", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PriorityRank = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductionPlanItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductionPlanItems_ProductionPlanImports_ProductionPlanImp~",
                        column: x => x.ProductionPlanImportId,
                        principalTable: "ProductionPlanImports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionPlanImports_FileName",
                table: "ProductionPlanImports",
                column: "FileName");

            migrationBuilder.CreateIndex(
                name: "IX_ProductionPlanImports_UploadedAt",
                table: "ProductionPlanImports",
                column: "UploadedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ProductionPlanItems_Model",
                table: "ProductionPlanItems",
                column: "Model");

            migrationBuilder.CreateIndex(
                name: "IX_ProductionPlanItems_PriorityRank",
                table: "ProductionPlanItems",
                column: "PriorityRank");

            migrationBuilder.CreateIndex(
                name: "IX_ProductionPlanItems_ProductionPlanImportId",
                table: "ProductionPlanItems",
                column: "ProductionPlanImportId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductionPlanItems_StartDate",
                table: "ProductionPlanItems",
                column: "StartDate");

            migrationBuilder.CreateIndex(
                name: "IX_ProductionPlanItems_WoNo",
                table: "ProductionPlanItems",
                column: "WoNo");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductionPlanItems");

            migrationBuilder.DropTable(
                name: "ProductionPlanImports");
        }
    }
}
