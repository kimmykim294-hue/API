using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260619094500_AddSubOrderIdToOrderIntegrationRequests")]
    public partial class AddSubOrderIdToOrderIntegrationRequests : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SubOrderId",
                table: "OrderIntegrationRequests",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderIntegrationRequests_SubOrderId",
                table: "OrderIntegrationRequests",
                column: "SubOrderId");

            migrationBuilder.DropIndex(
                name: "IX_OrderIntegrationRequests_OrderId_RequestType",
                table: "OrderIntegrationRequests");

            migrationBuilder.CreateIndex(
                name: "IX_OrderIntegrationRequests_OrderId_SubOrderId_RequestType",
                table: "OrderIntegrationRequests",
                columns: new[] { "OrderId", "SubOrderId", "RequestType" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_OrderIntegrationRequests_OrderSubOrders_SubOrderId",
                table: "OrderIntegrationRequests",
                column: "SubOrderId",
                principalTable: "OrderSubOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrderIntegrationRequests_OrderSubOrders_SubOrderId",
                table: "OrderIntegrationRequests");

            migrationBuilder.DropIndex(
                name: "IX_OrderIntegrationRequests_OrderId_SubOrderId_RequestType",
                table: "OrderIntegrationRequests");

            migrationBuilder.CreateIndex(
                name: "IX_OrderIntegrationRequests_OrderId_RequestType",
                table: "OrderIntegrationRequests",
                columns: new[] { "OrderId", "RequestType" },
                unique: true);

            migrationBuilder.DropIndex(
                name: "IX_OrderIntegrationRequests_SubOrderId",
                table: "OrderIntegrationRequests");

            migrationBuilder.DropColumn(
                name: "SubOrderId",
                table: "OrderIntegrationRequests");
        }
    }
}
