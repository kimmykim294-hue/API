using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260529093000_AddPerformanceIndexes")]
    /// <inheritdoc />
    public partial class AddPerformanceIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_OrderNotifications_RecipientAuthUserKey_ShipmentId_LotNo_IsRead",
                table: "OrderNotifications",
                columns: new[] { "RecipientAuthUserKey", "ShipmentId", "LotNo", "IsRead" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderStepLogs_StepAt_ActionByAuthUserKey",
                table: "OrderStepLogs",
                columns: new[] { "StepAt", "ActionByAuthUserKey" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderStepLogs_StepAt_ActionByName",
                table: "OrderStepLogs",
                columns: new[] { "StepAt", "ActionByName" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubItemPrepareLots_CreatedAt",
                table: "OrderSubItemPrepareLots",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubItemPrepareLots_CreatedAt_ShipmentId",
                table: "OrderSubItemPrepareLots",
                columns: new[] { "CreatedAt", "ShipmentId" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubOrders_CurrentStatus_CreatedAt",
                table: "OrderSubOrders",
                columns: new[] { "CurrentStatus", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubOrders_LocationType_CreatedAt",
                table: "OrderSubOrders",
                columns: new[] { "LocationType", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderSummarySnapshots_CreatedByAuthUserKey_CreatedAt",
                table: "OrderSummarySnapshots",
                columns: new[] { "CreatedByAuthUserKey", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderSummarySnapshots_CurrentStatus_CreatedAt",
                table: "OrderSummarySnapshots",
                columns: new[] { "CurrentStatus", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderSummarySnapshots_DropoffStation_CreatedAt",
                table: "OrderSummarySnapshots",
                columns: new[] { "DropoffStation", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrderNotifications_RecipientAuthUserKey_ShipmentId_LotNo_IsRead",
                table: "OrderNotifications");

            migrationBuilder.DropIndex(
                name: "IX_OrderStepLogs_StepAt_ActionByAuthUserKey",
                table: "OrderStepLogs");

            migrationBuilder.DropIndex(
                name: "IX_OrderStepLogs_StepAt_ActionByName",
                table: "OrderStepLogs");

            migrationBuilder.DropIndex(
                name: "IX_OrderSubItemPrepareLots_CreatedAt",
                table: "OrderSubItemPrepareLots");

            migrationBuilder.DropIndex(
                name: "IX_OrderSubItemPrepareLots_CreatedAt_ShipmentId",
                table: "OrderSubItemPrepareLots");

            migrationBuilder.DropIndex(
                name: "IX_OrderSubOrders_CurrentStatus_CreatedAt",
                table: "OrderSubOrders");

            migrationBuilder.DropIndex(
                name: "IX_OrderSubOrders_LocationType_CreatedAt",
                table: "OrderSubOrders");

            migrationBuilder.DropIndex(
                name: "IX_OrderSummarySnapshots_CreatedByAuthUserKey_CreatedAt",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropIndex(
                name: "IX_OrderSummarySnapshots_CurrentStatus_CreatedAt",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropIndex(
                name: "IX_OrderSummarySnapshots_DropoffStation_CreatedAt",
                table: "OrderSummarySnapshots");
        }
    }
}
