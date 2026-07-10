using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddItemStatusToOrderItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Orders_WorkOrders_WorkOrderId",
                table: "Orders");

            migrationBuilder.AddColumn<string>(
                name: "ItemStatus",
                table: "OrderItems",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_WorkOrders_WorkOrderId",
                table: "Orders",
                column: "WorkOrderId",
                principalTable: "WorkOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Orders_WorkOrders_WorkOrderId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ItemStatus",
                table: "OrderItems");

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_WorkOrders_WorkOrderId",
                table: "Orders",
                column: "WorkOrderId",
                principalTable: "WorkOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
