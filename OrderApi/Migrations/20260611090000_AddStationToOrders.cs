using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260611090000_AddStationToOrders")]
    public partial class AddStationToOrders : Migration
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
                          AND column_name = 'Station'
                    ) THEN
                        ALTER TABLE "Orders" ADD COLUMN "Station" text NOT NULL DEFAULT '';
                        UPDATE "Orders"
                        SET "Station" = "DropoffStation"
                        WHERE "Station" = '';
                    END IF;

                    IF NOT EXISTS (
                        SELECT 1
                        FROM information_schema.columns
                        WHERE table_name = 'OrderSummarySnapshots'
                          AND column_name = 'Station'
                    ) THEN
                        ALTER TABLE "OrderSummarySnapshots" ADD COLUMN "Station" text NOT NULL DEFAULT '';
                    END IF;

                    UPDATE "OrderSummarySnapshots" s
                    SET "Station" = o."Station"
                    FROM "Orders" o
                    WHERE s."OrderId" = o."Id"
                      AND s."Station" = '';
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Station",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "Station",
                table: "Orders");
        }
    }
}
