using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddOmsShipmentFlow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LastSyncAt",
                table: "OrderItems",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TmsReferenceId",
                table: "OrderItems",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OrderItemShipments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderItemId = table.Column<int>(type: "integer", nullable: false),
                    ShipmentGroupNo = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    PlannedQty = table.Column<decimal>(type: "numeric", nullable: false),
                    ReceivedQty = table.Column<decimal>(type: "numeric", nullable: false),
                    TmsReferenceId = table.Column<string>(type: "text", nullable: false),
                    TrackingNo = table.Column<string>(type: "text", nullable: false),
                    PickupLocation = table.Column<string>(type: "text", nullable: false),
                    FromLocation = table.Column<string>(type: "text", nullable: false),
                    ToLocation = table.Column<string>(type: "text", nullable: false),
                    DeliveryBy = table.Column<string>(type: "text", nullable: false),
                    DeliverySystem = table.Column<string>(type: "text", nullable: false),
                    ReceiverName = table.Column<string>(type: "text", nullable: false),
                    CancelReason = table.Column<string>(type: "text", nullable: false),
                    RejectReason = table.Column<string>(type: "text", nullable: false),
                    DispatchAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PlannedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IntransitAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PodAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReceivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastSyncAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderItemShipments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderItemShipments_OrderItems_OrderItemId",
                        column: x => x.OrderItemId,
                        principalTable: "OrderItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderItems_ItemStatus",
                table: "OrderItems",
                column: "ItemStatus");

            migrationBuilder.CreateIndex(
                name: "IX_OrderItemShipments_LastSyncAt",
                table: "OrderItemShipments",
                column: "LastSyncAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrderItemShipments_OrderItemId",
                table: "OrderItemShipments",
                column: "OrderItemId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderItemShipments_OrderItemId_ShipmentGroupNo",
                table: "OrderItemShipments",
                columns: new[] { "OrderItemId", "ShipmentGroupNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderItemShipments_ShipmentGroupNo",
                table: "OrderItemShipments",
                column: "ShipmentGroupNo");

            migrationBuilder.CreateIndex(
                name: "IX_OrderItemShipments_Status",
                table: "OrderItemShipments",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_OrderItemShipments_TmsReferenceId",
                table: "OrderItemShipments",
                column: "TmsReferenceId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderItemShipments_TrackingNo",
                table: "OrderItemShipments",
                column: "TrackingNo");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderItemShipments");

            migrationBuilder.DropIndex(
                name: "IX_OrderItems_ItemStatus",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "LastSyncAt",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "TmsReferenceId",
                table: "OrderItems");
        }
    }
}
