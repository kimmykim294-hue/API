using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260608093000_AddOrderSubOrderDispatchSyncState")]
    public partial class AddOrderSubOrderDispatchSyncState : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "WarehouseAssignedAt",
                table: "OrderSubOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TmsDispatchLastError",
                table: "OrderSubOrders",
                type: "text",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "WarehouseAssignedAt",
                table: "OrderSubOrders");

            migrationBuilder.DropColumn(
                name: "TmsDispatchLastError",
                table: "OrderSubOrders");
        }
    }
}
