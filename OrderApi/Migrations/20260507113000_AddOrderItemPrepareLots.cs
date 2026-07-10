using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20260507113000_AddOrderItemPrepareLots")]
public class AddOrderItemPrepareLots : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "PickupLocation",
            table: "OrderItems");

        migrationBuilder.CreateTable(
            name: "OrderItemPrepareLots",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                OrderItemId = table.Column<int>(type: "integer", nullable: false),
                LotNo = table.Column<string>(type: "text", nullable: false),
                Qty = table.Column<decimal>(type: "numeric", nullable: false),
                TotalWeight = table.Column<decimal>(type: "numeric", nullable: false, defaultValue: 0m),
                Location = table.Column<string>(type: "text", nullable: true),
                PickupLocation = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrderItemPrepareLots", x => x.Id);
                table.ForeignKey(
                    name: "FK_OrderItemPrepareLots_OrderItems_OrderItemId",
                    column: x => x.OrderItemId,
                    principalTable: "OrderItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_OrderItemPrepareLots_LotNo",
            table: "OrderItemPrepareLots",
            column: "LotNo");

        migrationBuilder.CreateIndex(
            name: "IX_OrderItemPrepareLots_OrderItemId",
            table: "OrderItemPrepareLots",
            column: "OrderItemId");

        migrationBuilder.CreateIndex(
            name: "IX_OrderItemPrepareLots_PickupLocation",
            table: "OrderItemPrepareLots",
            column: "PickupLocation");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "OrderItemPrepareLots");

        migrationBuilder.AddColumn<string>(
            name: "PickupLocation",
            table: "OrderItems",
            type: "text",
            nullable: false,
            defaultValue: string.Empty);
    }
}
