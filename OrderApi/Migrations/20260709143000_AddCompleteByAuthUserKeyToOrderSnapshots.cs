using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20260709143000_AddCompleteByAuthUserKeyToOrderSnapshots")]
public partial class AddCompleteByAuthUserKeyToOrderSnapshots : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "OrderTimelineSnapshots"
            ADD COLUMN IF NOT EXISTS "CompleteByAuthUserKey" text NOT NULL DEFAULT '';
            """);

        migrationBuilder.Sql("""
            ALTER TABLE "OrderSummarySnapshots"
            ADD COLUMN IF NOT EXISTS "CompleteByAuthUserKey" text NOT NULL DEFAULT '';
            """);

        migrationBuilder.Sql("""
            UPDATE "OrderTimelineSnapshots" timeline
            SET "CompleteByAuthUserKey" = COALESCE(complete_log."ActionByAuthUserKey", '')
            FROM (
                SELECT DISTINCT ON ("OrderId")
                    "OrderId",
                    "ActionByAuthUserKey"
                FROM "OrderStepLogs"
                WHERE "StepName" = 'COMPLETE'
                  AND "StepAt" IS NOT NULL
                ORDER BY "OrderId", "StepAt" DESC, "Id" DESC
            ) AS complete_log
            WHERE timeline."OrderId" = complete_log."OrderId";
            """);

        migrationBuilder.Sql("""
            UPDATE "OrderSummarySnapshots" summary
            SET "CompleteByAuthUserKey" = COALESCE(timeline."CompleteByAuthUserKey", '')
            FROM "OrderTimelineSnapshots" timeline
            WHERE summary."OrderId" = timeline."OrderId";
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "OrderSummarySnapshots"
            DROP COLUMN IF EXISTS "CompleteByAuthUserKey";
            """);

        migrationBuilder.Sql("""
            ALTER TABLE "OrderTimelineSnapshots"
            DROP COLUMN IF EXISTS "CompleteByAuthUserKey";
            """);
    }
}
