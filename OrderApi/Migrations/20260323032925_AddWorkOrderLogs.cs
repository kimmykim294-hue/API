using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkOrderLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkOrderLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    WorkOrderId = table.Column<int>(type: "integer", nullable: false),
                    WoNo = table.Column<string>(type: "text", nullable: false),
                    Action = table.Column<string>(type: "text", nullable: false),
                    ActionAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ActionByName = table.Column<string>(type: "text", nullable: false),
                    Detail = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkOrderLogs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrders_CreatedAt",
                table: "WorkOrders",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrders_WoNo",
                table: "WorkOrders",
                column: "WoNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderMaterials_MaterialNo",
                table: "WorkOrderMaterials",
                column: "MaterialNo");

            migrationBuilder.CreateIndex(
                name: "IX_OrderStepLogs_StepAt",
                table: "OrderStepLogs",
                column: "StepAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrderStepLogs_StepName",
                table: "OrderStepLogs",
                column: "StepName");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_CreatedAt",
                table: "Orders",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_CurrentStatus",
                table: "Orders",
                column: "CurrentStatus");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_OrderNo",
                table: "Orders",
                column: "OrderNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderLogs_ActionAt",
                table: "WorkOrderLogs",
                column: "ActionAt");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderLogs_WoNo",
                table: "WorkOrderLogs",
                column: "WoNo");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderLogs_WorkOrderId",
                table: "WorkOrderLogs",
                column: "WorkOrderId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkOrderLogs");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrders_CreatedAt",
                table: "WorkOrders");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrders_WoNo",
                table: "WorkOrders");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrderMaterials_MaterialNo",
                table: "WorkOrderMaterials");

            migrationBuilder.DropIndex(
                name: "IX_OrderStepLogs_StepAt",
                table: "OrderStepLogs");

            migrationBuilder.DropIndex(
                name: "IX_OrderStepLogs_StepName",
                table: "OrderStepLogs");

            migrationBuilder.DropIndex(
                name: "IX_Orders_CreatedAt",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_CurrentStatus",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_OrderNo",
                table: "Orders");
        }
    }
}
