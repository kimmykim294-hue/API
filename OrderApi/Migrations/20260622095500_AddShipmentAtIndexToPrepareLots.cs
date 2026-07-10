using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    public partial class AddShipmentAtIndexToPrepareLots : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_OrderSubItemPrepareLots_ShipmentAt",
                table: "OrderSubItemPrepareLots",
                column: "ShipmentAt");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrderSubItemPrepareLots_ShipmentAt",
                table: "OrderSubItemPrepareLots");
        }
    }
}
