using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderTimelineSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrderTimelineSnapshots",
                columns: table => new
                {
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    PreparingAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PreparingByName = table.Column<string>(type: "text", nullable: false),
                    Shipment1At = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Shipment2At = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Complete1At = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Complete2At = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ShipmentRoundCount = table.Column<int>(type: "integer", nullable: false),
                    CompleteRoundCount = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderTimelineSnapshots", x => x.OrderId);
                    table.ForeignKey(
                        name: "FK_OrderTimelineSnapshots_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderStepLogs_OrderId_StepName_StepAt",
                table: "OrderStepLogs",
                columns: new[] { "OrderId", "StepName", "StepAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderItemShipments_OrderItemId_ShipmentId",
                table: "OrderItemShipments",
                columns: new[] { "OrderItemId", "ShipmentId" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderTimelineSnapshots_Complete1At",
                table: "OrderTimelineSnapshots",
                column: "Complete1At");

            migrationBuilder.CreateIndex(
                name: "IX_OrderTimelineSnapshots_PreparingAt",
                table: "OrderTimelineSnapshots",
                column: "PreparingAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrderTimelineSnapshots_Shipment1At",
                table: "OrderTimelineSnapshots",
                column: "Shipment1At");

            migrationBuilder.CreateIndex(
                name: "IX_OrderTimelineSnapshots_UpdatedAt",
                table: "OrderTimelineSnapshots",
                column: "UpdatedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderTimelineSnapshots");

            migrationBuilder.DropIndex(
                name: "IX_OrderStepLogs_OrderId_StepName_StepAt",
                table: "OrderStepLogs");

            migrationBuilder.DropIndex(
                name: "IX_OrderItemShipments_OrderItemId_ShipmentId",
                table: "OrderItemShipments");
        }
    }
}
