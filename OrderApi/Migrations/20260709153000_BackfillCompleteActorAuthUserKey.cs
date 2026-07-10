using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20260709153000_BackfillCompleteActorAuthUserKey")]
public partial class BackfillCompleteActorAuthUserKey : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            UPDATE "OrderStepLogs" log
            SET "ActionByAuthUserKey" = app_user."AuthUserKey"
            FROM "AppUsers" app_user
            WHERE log."StepName" = 'COMPLETE'
              AND COALESCE(BTRIM(log."ActionByAuthUserKey"), '') = ''
              AND COALESCE(BTRIM(log."ActionByName"), '') <> ''
              AND LOWER(BTRIM(log."ActionByName")) = LOWER(BTRIM(app_user."DisplayName"));
            """);

        migrationBuilder.Sql("""
            UPDATE "OrderTimelineSnapshots" timeline
            SET "CompleteByAuthUserKey" = COALESCE(complete_log."ActionByAuthUserKey", ''),
                "CompleteByName" = COALESCE(complete_log."ActionByName", '')
            FROM (
                SELECT DISTINCT ON ("OrderId")
                    "OrderId",
                    "ActionByAuthUserKey",
                    "ActionByName"
                FROM "OrderStepLogs"
                WHERE "StepName" = 'COMPLETE'
                  AND "StepAt" IS NOT NULL
                ORDER BY "OrderId", "StepAt" DESC, "Id" DESC
            ) AS complete_log
            WHERE timeline."OrderId" = complete_log."OrderId";
            """);

        migrationBuilder.Sql("""
            UPDATE "OrderSummarySnapshots" summary
            SET "CompleteByAuthUserKey" = COALESCE(timeline."CompleteByAuthUserKey", ''),
                "CompleteByName" = NULLIF(BTRIM(timeline."CompleteByName"), '')
            FROM "OrderTimelineSnapshots" timeline
            WHERE summary."OrderId" = timeline."OrderId";
            """);

        // These tables are derived caches and will be rebuilt on the next dashboard request.
        migrationBuilder.Sql("""DELETE FROM "UserWorkDailySummaries";""");
        migrationBuilder.Sql("""DELETE FROM "OrderWorkSegments";""");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
