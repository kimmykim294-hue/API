using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderSubOrderTimeToUse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "Orders" ADD COLUMN IF NOT EXISTS "TimeToUse" timestamp with time zone NULL;
                ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "TimeToUse" timestamp with time zone NULL;
                """);

            migrationBuilder.Sql("""
                UPDATE "OrderSubOrders" AS so
                SET "TimeToUse" = COALESCE(o."TimeToUse", s."TimeToUse")
                FROM "Orders" AS o
                LEFT JOIN "OrderSummarySnapshots" AS s ON s."OrderId" = o."Id"
                WHERE so."OrderId" = o."Id"
                  AND so."TimeToUse" IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "OrderSubOrders" DROP COLUMN IF EXISTS "TimeToUse";
                -- Keep Orders.TimeToUse because it is the parent source of truth.
                """);
        }
    }
}
