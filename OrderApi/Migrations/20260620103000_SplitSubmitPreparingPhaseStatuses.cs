using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260620103000_SplitSubmitPreparingPhaseStatuses")]
    public partial class SplitSubmitPreparingPhaseStatuses : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TmsAttemptCount",
                table: "OrderIntegrationRequests",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime?>(
                name: "TmsCompletedAt",
                table: "OrderIntegrationRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TmsLastErrorMessage",
                table: "OrderIntegrationRequests",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime?>(
                name: "TmsLockedAt",
                table: "OrderIntegrationRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TmsStatus",
                table: "OrderIntegrationRequests",
                type: "text",
                nullable: false,
                defaultValue: "PENDING");

            migrationBuilder.AddColumn<int>(
                name: "WarehouseAttemptCount",
                table: "OrderIntegrationRequests",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime?>(
                name: "WarehouseCompletedAt",
                table: "OrderIntegrationRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WarehouseLastErrorMessage",
                table: "OrderIntegrationRequests",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime?>(
                name: "WarehouseLockedAt",
                table: "OrderIntegrationRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WarehouseStatus",
                table: "OrderIntegrationRequests",
                type: "text",
                nullable: false,
                defaultValue: "PENDING");

            migrationBuilder.Sql("""
                UPDATE "OrderIntegrationRequests"
                SET
                    "WarehouseStatus" = COALESCE(NULLIF("Status", ''), 'PENDING'),
                    "TmsStatus" = COALESCE(NULLIF("Status", ''), 'PENDING'),
                    "WarehouseAttemptCount" = COALESCE("AttemptCount", 0),
                    "TmsAttemptCount" = COALESCE("AttemptCount", 0),
                    "WarehouseLastErrorMessage" = "LastErrorMessage",
                    "TmsLastErrorMessage" = "LastErrorMessage",
                    "WarehouseLockedAt" = "LockedAt",
                    "TmsLockedAt" = "LockedAt",
                    "WarehouseCompletedAt" = "CompletedAt",
                    "TmsCompletedAt" = "CompletedAt"
                WHERE "RequestType" = 'SUBMIT_PREPARING';
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TmsAttemptCount",
                table: "OrderIntegrationRequests");

            migrationBuilder.DropColumn(
                name: "TmsCompletedAt",
                table: "OrderIntegrationRequests");

            migrationBuilder.DropColumn(
                name: "TmsLastErrorMessage",
                table: "OrderIntegrationRequests");

            migrationBuilder.DropColumn(
                name: "TmsLockedAt",
                table: "OrderIntegrationRequests");

            migrationBuilder.DropColumn(
                name: "TmsStatus",
                table: "OrderIntegrationRequests");

            migrationBuilder.DropColumn(
                name: "WarehouseAttemptCount",
                table: "OrderIntegrationRequests");

            migrationBuilder.DropColumn(
                name: "WarehouseCompletedAt",
                table: "OrderIntegrationRequests");

            migrationBuilder.DropColumn(
                name: "WarehouseLastErrorMessage",
                table: "OrderIntegrationRequests");

            migrationBuilder.DropColumn(
                name: "WarehouseLockedAt",
                table: "OrderIntegrationRequests");

            migrationBuilder.DropColumn(
                name: "WarehouseStatus",
                table: "OrderIntegrationRequests");
        }
    }
}
