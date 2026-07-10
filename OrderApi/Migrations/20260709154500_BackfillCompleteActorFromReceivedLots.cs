using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20260709154500_BackfillCompleteActorFromReceivedLots")]
public partial class BackfillCompleteActorFromReceivedLots : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            UPDATE "OrderStepLogs" complete_log
            SET "ActionByAuthUserKey" = latest_receiver."ReceivedByAuthUserKey",
                "ActionByName" = COALESCE(
                    NULLIF(BTRIM(latest_receiver."ReceivedBy"), ''),
                    complete_log."ActionByName")
            FROM (
                SELECT DISTINCT ON (sub_order."OrderId")
                    sub_order."OrderId",
                    lot."ReceivedByAuthUserKey",
                    lot."ReceivedBy"
                FROM "OrderSubItemPrepareLots" lot
                INNER JOIN "OrderSubItems" sub_item
                    ON sub_item."Id" = lot."OrderSubItemId"
                INNER JOIN "OrderSubOrders" sub_order
                    ON sub_order."Id" = sub_item."OrderSubOrderId"
                WHERE COALESCE(BTRIM(lot."ReceivedByAuthUserKey"), '') <> ''
                ORDER BY
                    sub_order."OrderId",
                    lot."ReceivedAt" DESC NULLS LAST,
                    lot."Id" DESC
            ) latest_receiver
            WHERE complete_log."OrderId" = latest_receiver."OrderId"
              AND complete_log."StepName" = 'COMPLETE'
              AND COALESCE(BTRIM(complete_log."ActionByAuthUserKey"), '') = '';
            """);

        migrationBuilder.Sql("""
            UPDATE "OrderTimelineSnapshots" timeline
            SET "CompleteByAuthUserKey" = complete_log."ActionByAuthUserKey",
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
            ) complete_log
            WHERE timeline."OrderId" = complete_log."OrderId"
              AND COALESCE(BTRIM(complete_log."ActionByAuthUserKey"), '') <> '';
            """);

        migrationBuilder.Sql("""
            UPDATE "OrderSummarySnapshots" summary
            SET "CompleteByAuthUserKey" = timeline."CompleteByAuthUserKey",
                "CompleteByName" = NULLIF(BTRIM(timeline."CompleteByName"), '')
            FROM "OrderTimelineSnapshots" timeline
            WHERE summary."OrderId" = timeline."OrderId"
              AND COALESCE(BTRIM(timeline."CompleteByAuthUserKey"), '') <> '';
            """);

        migrationBuilder.Sql("""DELETE FROM "UserWorkDailySummaries";""");
        migrationBuilder.Sql("""DELETE FROM "OrderWorkSegments";""");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
