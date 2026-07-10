using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260620090000_AddOrderTypeToSubOrders")]
    public partial class AddOrderTypeToSubOrders : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1
                        FROM information_schema.columns
                        WHERE table_name = 'OrderSubOrders'
                          AND column_name = 'OrderType'
                    ) THEN
                        ALTER TABLE "OrderSubOrders" ADD COLUMN "OrderType" text NOT NULL DEFAULT 'NORMAL';
                    END IF;

                    UPDATE "OrderSubOrders"
                    SET "OrderType" = 'NORMAL'
                    WHERE "OrderType" IS NULL OR btrim("OrderType") = '';
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OrderType",
                table: "OrderSubOrders");
        }
    }
}
