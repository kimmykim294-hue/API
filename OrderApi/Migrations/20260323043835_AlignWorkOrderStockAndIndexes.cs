using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AlignWorkOrderStockAndIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_WorkOrders_Line",
                table: "WorkOrders",
                column: "Line");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrders_Model",
                table: "WorkOrders",
                column: "Model");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrders_StatusWO",
                table: "WorkOrders",
                column: "StatusWO");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderMaterials_WorkOrderId_MaterialNo",
                table: "WorkOrderMaterials",
                columns: new[] { "WorkOrderId", "MaterialNo" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderLogs_Action",
                table: "WorkOrderLogs",
                column: "Action");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderLogs_ActionByName",
                table: "WorkOrderLogs",
                column: "ActionByName");

            migrationBuilder.CreateIndex(
                name: "IX_OrderStepLogs_ActionByName",
                table: "OrderStepLogs",
                column: "ActionByName");

            migrationBuilder.CreateIndex(
                name: "IX_OrderStepLogs_DeliveryType",
                table: "OrderStepLogs",
                column: "DeliveryType");

            migrationBuilder.CreateIndex(
                name: "IX_OrderStepLogs_DropoffLocation",
                table: "OrderStepLogs",
                column: "DropoffLocation");

            migrationBuilder.CreateIndex(
                name: "IX_OrderStepLogs_PickupLocation",
                table: "OrderStepLogs",
                column: "PickupLocation");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_CreatedByName",
                table: "Orders",
                column: "CreatedByName");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_DropoffStation",
                table: "Orders",
                column: "DropoffStation");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_Line",
                table: "Orders",
                column: "Line");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_Model",
                table: "Orders",
                column: "Model");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TimeToUse",
                table: "Orders",
                column: "TimeToUse");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_WONo",
                table: "Orders",
                column: "WONo");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WorkOrders_Line",
                table: "WorkOrders");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrders_Model",
                table: "WorkOrders");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrders_StatusWO",
                table: "WorkOrders");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrderMaterials_WorkOrderId_MaterialNo",
                table: "WorkOrderMaterials");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrderLogs_Action",
                table: "WorkOrderLogs");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrderLogs_ActionByName",
                table: "WorkOrderLogs");

            migrationBuilder.DropIndex(
                name: "IX_OrderStepLogs_ActionByName",
                table: "OrderStepLogs");

            migrationBuilder.DropIndex(
                name: "IX_OrderStepLogs_DeliveryType",
                table: "OrderStepLogs");

            migrationBuilder.DropIndex(
                name: "IX_OrderStepLogs_DropoffLocation",
                table: "OrderStepLogs");

            migrationBuilder.DropIndex(
                name: "IX_OrderStepLogs_PickupLocation",
                table: "OrderStepLogs");

            migrationBuilder.DropIndex(
                name: "IX_Orders_CreatedByName",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_DropoffStation",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_Line",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_Model",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TimeToUse",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_WONo",
                table: "Orders");
        }
    }
}
