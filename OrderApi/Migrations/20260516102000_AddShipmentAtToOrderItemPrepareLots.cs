using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    public partial class AddShipmentAtToOrderItemPrepareLots : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "OrderItemPrepareLots"
                ADD COLUMN IF NOT EXISTS "ShipmentAt" timestamp with time zone NULL;

                UPDATE "OrderItemPrepareLots"
                SET "ShipmentAt" = "CreatedAt"
                WHERE "ShipmentAt" IS NULL
                  AND "ShipmentId" IS NOT NULL
                  AND "ShipmentId" <> '';
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "OrderItemPrepareLots"
                DROP COLUMN IF EXISTS "ShipmentAt";
                """);
        }
    }
}
