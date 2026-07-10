using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class RenameOrderSubPrepareAreaToLocationType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "PrepareArea",
                table: "OrderSubOrders",
                newName: "LocationType");

            migrationBuilder.RenameIndex(
                name: "IX_OrderSubOrders_PrepareArea",
                table: "OrderSubOrders",
                newName: "IX_OrderSubOrders_LocationType");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "LocationType",
                table: "OrderSubOrders",
                newName: "PrepareArea");

            migrationBuilder.RenameIndex(
                name: "IX_OrderSubOrders_LocationType",
                table: "OrderSubOrders",
                newName: "IX_OrderSubOrders_PrepareArea");
        }
    }
}
