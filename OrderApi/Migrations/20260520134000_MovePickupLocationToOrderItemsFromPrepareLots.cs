using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class MovePickupLocationToOrderItemsFromPrepareLots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PickupLocation",
                table: "OrderItems",
                type: "text",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "OrderItems" oi
                SET "PickupLocation" = src."PickupLocation"
                FROM (
                    SELECT "OrderItemId", MIN("PickupLocation") AS "PickupLocation"
                    FROM "OrderItemPrepareLots"
                    WHERE "PickupLocation" IS NOT NULL AND btrim("PickupLocation") <> ''
                    GROUP BY "OrderItemId"
                ) src
                WHERE oi."Id" = src."OrderItemId"
                  AND (oi."PickupLocation" IS NULL OR btrim(oi."PickupLocation") = '');
                """);

            migrationBuilder.DropColumn(
                name: "PickupLocation",
                table: "OrderItemPrepareLots");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PickupLocation",
                table: "OrderItemPrepareLots",
                type: "text",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "OrderItemPrepareLots" opl
                SET "PickupLocation" = oi."PickupLocation"
                FROM "OrderItems" oi
                WHERE opl."OrderItemId" = oi."Id"
                  AND oi."PickupLocation" IS NOT NULL
                  AND btrim(oi."PickupLocation") <> '';
                """);

            migrationBuilder.DropColumn(
                name: "PickupLocation",
                table: "OrderItems");
        }
    }
}
