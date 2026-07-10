using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20260508093000_AddTmsFieldsToOrderItemPrepareLots")]
public class AddTmsFieldsToOrderItemPrepareLots : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "OrderItemPrepareLots"
            ADD COLUMN IF NOT EXISTS "PartNo" text NOT NULL DEFAULT '',
            ADD COLUMN IF NOT EXISTS "ShipmentId" text,
            ADD COLUMN IF NOT EXISTS "DeliveryBy" text,
            ADD COLUMN IF NOT EXISTS "ReceivedBy" text,
            ADD COLUMN IF NOT EXISTS "ReceivedAt" timestamp with time zone,
            ADD COLUMN IF NOT EXISTS "RejectReason" text;
            """);

        migrationBuilder.Sql("""
            UPDATE "OrderItemPrepareLots" lots
            SET "PartNo" = COALESCE(NULLIF(lots."PartNo", ''), items."MaterialNo")
            FROM "OrderItems" items
            WHERE lots."OrderItemId" = items."Id";
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "OrderItemPrepareLots"
            DROP COLUMN IF EXISTS "RejectReason",
            DROP COLUMN IF EXISTS "ReceivedAt",
            DROP COLUMN IF EXISTS "ReceivedBy",
            DROP COLUMN IF EXISTS "DeliveryBy",
            DROP COLUMN IF EXISTS "ShipmentId",
            DROP COLUMN IF EXISTS "PartNo";
            """);
    }
}
