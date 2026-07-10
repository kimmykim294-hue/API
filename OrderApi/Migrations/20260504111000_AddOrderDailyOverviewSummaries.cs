using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260504111000_AddOrderDailyOverviewSummaries")]
    public class AddOrderDailyOverviewSummaries : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrderDailyOverviewRefreshQueues",
                columns: table => new
                {
                    SummaryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EnqueuedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderDailyOverviewRefreshQueues", x => x.SummaryDate);
                });

            migrationBuilder.CreateTable(
                name: "OrderDailyOverviewSummaries",
                columns: table => new
                {
                    SummaryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalOrders = table.Column<int>(type: "integer", nullable: false),
                    CompletedOnTime = table.Column<int>(type: "integer", nullable: false),
                    CompletedLate = table.Column<int>(type: "integer", nullable: false),
                    OrdersNotComplete = table.Column<int>(type: "integer", nullable: false),
                    AmrOrders = table.Column<int>(type: "integer", nullable: false),
                    ManualOrders = table.Column<int>(type: "integer", nullable: false),
                    OrderPlacedCount = table.Column<int>(type: "integer", nullable: false),
                    PreparingCount = table.Column<int>(type: "integer", nullable: false),
                    ShipmentCount = table.Column<int>(type: "integer", nullable: false),
                    ShipmentPartialCount = table.Column<int>(type: "integer", nullable: false),
                    CompleteCount = table.Column<int>(type: "integer", nullable: false),
                    CancelCount = table.Column<int>(type: "integer", nullable: false),
                    RejectCount = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderDailyOverviewSummaries", x => x.SummaryDate);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderItemShipments_DeliverySystem",
                table: "OrderItemShipments",
                column: "DeliverySystem");

            migrationBuilder.CreateIndex(
                name: "IX_OrderItemShipments_DeliverySystem_OrderItemId",
                table: "OrderItemShipments",
                columns: new[] { "DeliverySystem", "OrderItemId" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderDailyOverviewRefreshQueues_EnqueuedAt",
                table: "OrderDailyOverviewRefreshQueues",
                column: "EnqueuedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrderDailyOverviewRefreshQueues_UpdatedAt",
                table: "OrderDailyOverviewRefreshQueues",
                column: "UpdatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrderDailyOverviewSummaries_UpdatedAt",
                table: "OrderDailyOverviewSummaries",
                column: "UpdatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Shipments_DeliverySystem",
                table: "Shipments",
                column: "DeliverySystem");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Shipments_DeliverySystem",
                table: "Shipments");

            migrationBuilder.DropIndex(
                name: "IX_OrderItemShipments_DeliverySystem",
                table: "OrderItemShipments");

            migrationBuilder.DropIndex(
                name: "IX_OrderItemShipments_DeliverySystem_OrderItemId",
                table: "OrderItemShipments");

            migrationBuilder.DropTable(
                name: "OrderDailyOverviewRefreshQueues");

            migrationBuilder.DropTable(
                name: "OrderDailyOverviewSummaries");
        }
    }
}
