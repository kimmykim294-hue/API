using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260619090000_AddOrderTypeToOrders")]
    public partial class AddOrderTypeToOrders : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1
                        FROM information_schema.columns
                        WHERE table_name = 'Orders'
                          AND column_name = 'OrderType'
                    ) THEN
                        ALTER TABLE "Orders" ADD COLUMN "OrderType" text NOT NULL DEFAULT 'NORMAL';
                    END IF;

                    IF NOT EXISTS (
                        SELECT 1
                        FROM information_schema.columns
                        WHERE table_name = 'OrderSummarySnapshots'
                          AND column_name = 'OrderType'
                    ) THEN
                        ALTER TABLE "OrderSummarySnapshots" ADD COLUMN "OrderType" text NOT NULL DEFAULT 'NORMAL';
                    END IF;

                    UPDATE "Orders"
                    SET "OrderType" = 'NORMAL'
                    WHERE "OrderType" IS NULL OR btrim("OrderType") = '';

                    UPDATE "OrderSummarySnapshots" s
                    SET "OrderType" = o."OrderType"
                    FROM "Orders" o
                    WHERE s."OrderId" = o."Id"
                      AND (s."OrderType" IS NULL OR btrim(s."OrderType") = '');
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OrderType",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "OrderType",
                table: "Orders");
        }
    }
}
