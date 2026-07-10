using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260422102000_AddCompleteFieldsToOrderSnapshots")]
    public partial class AddCompleteFieldsToOrderSnapshots : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "OrderTimelineSnapshots"
                ADD COLUMN IF NOT EXISTS "CompleteAt" timestamp with time zone NULL;
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "OrderTimelineSnapshots"
                ADD COLUMN IF NOT EXISTS "CompleteByName" text NOT NULL DEFAULT '';
                """);

            migrationBuilder.Sql("""
                CREATE INDEX IF NOT EXISTS "IX_OrderTimelineSnapshots_CompleteAt"
                ON "OrderTimelineSnapshots" ("CompleteAt");
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "OrderSummarySnapshots"
                ADD COLUMN IF NOT EXISTS "CompleteAt" timestamp with time zone NULL;
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "OrderSummarySnapshots"
                ADD COLUMN IF NOT EXISTS "CompleteByName" text NULL;
                """);

            migrationBuilder.Sql("""
                CREATE INDEX IF NOT EXISTS "IX_OrderSummarySnapshots_CompleteAt"
                ON "OrderSummarySnapshots" ("CompleteAt");
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP INDEX IF EXISTS "IX_OrderTimelineSnapshots_CompleteAt";
                """);

            migrationBuilder.Sql("""
                DROP INDEX IF EXISTS "IX_OrderSummarySnapshots_CompleteAt";
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "OrderTimelineSnapshots"
                DROP COLUMN IF EXISTS "CompleteAt";
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "OrderTimelineSnapshots"
                DROP COLUMN IF EXISTS "CompleteByName";
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "OrderSummarySnapshots"
                DROP COLUMN IF EXISTS "CompleteAt";
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "OrderSummarySnapshots"
                DROP COLUMN IF EXISTS "CompleteByName";
                """);
        }
    }
}
