using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20260506102000_MovePickupLocationToOrderItems")]
public class MovePickupLocationToOrderItems : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "PickupLocation",
            table: "OrderItems",
            type: "text",
            nullable: false,
            defaultValue: string.Empty);

        migrationBuilder.DropColumn(
            name: "PickupLocation",
            table: "Orders");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "PickupLocation",
            table: "Orders",
            type: "text",
            nullable: false,
            defaultValue: string.Empty);

        migrationBuilder.DropColumn(
            name: "PickupLocation",
            table: "OrderItems");
    }
}
