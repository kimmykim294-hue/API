using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260526090000_DropWorkOrderLegacyTables")]
    public partial class DropWorkOrderLegacyTables : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrderItems_WorkOrderMaterials_WorkOrderMaterialId",
                table: "OrderItems");

            migrationBuilder.DropForeignKey(
                name: "FK_Orders_WorkOrders_WorkOrderId",
                table: "Orders");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkOrderMaterials_WorkOrders_WorkOrderId",
                table: "WorkOrderMaterials");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkOrderSummaryRefreshQueues_WorkOrders_WorkOrderId",
                table: "WorkOrderSummaryRefreshQueues");

            migrationBuilder.DropIndex(
                name: "IX_OrderItems_WorkOrderMaterialId",
                table: "OrderItems");

            migrationBuilder.DropIndex(
                name: "IX_Orders_WorkOrderId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "WorkOrderMaterialId",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "WorkOrderId",
                table: "Orders");

            migrationBuilder.DropTable(
                name: "WorkOrderLogs");

            migrationBuilder.DropTable(
                name: "WorkOrderSummaryRefreshQueues");

            migrationBuilder.DropTable(
                name: "WorkOrderMaterials");

            migrationBuilder.DropTable(
                name: "WorkOrders");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
