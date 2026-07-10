using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    [Migration("20260509092000_RemoveItemStatusFromOrderItems")]
    public partial class RemoveItemStatusFromOrderItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrderItems_ItemStatus",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "ItemStatus",
                table: "OrderItems");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ItemStatus",
                table: "OrderItems",
                type: "text",
                nullable: false,
                defaultValue: "ORDER_PLACED");

            migrationBuilder.CreateIndex(
                name: "IX_OrderItems_ItemStatus",
                table: "OrderItems",
                column: "ItemStatus");
        }
    }
}
