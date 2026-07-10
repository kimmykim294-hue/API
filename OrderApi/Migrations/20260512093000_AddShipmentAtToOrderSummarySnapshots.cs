using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260512093000_AddShipmentAtToOrderSummarySnapshots")]
    public partial class AddShipmentAtToOrderSummarySnapshots : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "OrderSummarySnapshots"
                ADD COLUMN IF NOT EXISTS "ShipmentAt" timestamp with time zone NULL;
                """);

            migrationBuilder.Sql("""
                UPDATE "OrderSummarySnapshots" s
                SET "ShipmentAt" = derived."ShipmentAt"
                FROM (
                    SELECT DISTINCT ON ("OrderId")
                        "OrderId",
                        shipment_at AS "ShipmentAt"
                    FROM (
                        SELECT
                            s2."OrderId",
                            (elem->>'RoundNo')::int AS round_no,
                            NULLIF(elem->>'ShipmentAt', '')::timestamp with time zone AS shipment_at
                        FROM "OrderSummarySnapshots" s2
                        CROSS JOIN LATERAL jsonb_array_elements(COALESCE(NULLIF(s2."ShipmentRoundsJson", '')::jsonb, '[]'::jsonb)) AS elem
                    ) x
                    WHERE shipment_at IS NOT NULL
                    ORDER BY "OrderId", round_no ASC, shipment_at ASC
                ) derived
                WHERE s."OrderId" = derived."OrderId";
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "OrderSummarySnapshots"
                DROP COLUMN IF EXISTS "ShipmentAt";
                """);
        }
    }
}
