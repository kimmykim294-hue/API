using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class RefactorOrderTimelineSnapshotsToRounds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ShipmentRoundsJson",
                table: "OrderTimelineSnapshots",
                type: "text",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.Sql(
                """
                UPDATE "OrderTimelineSnapshots"
                SET "ShipmentRoundsJson" = (
                    SELECT COALESCE(jsonb_agg(round_item ORDER BY round_no), '[]'::jsonb)::text
                    FROM (
                        SELECT
                            1 AS round_no,
                            jsonb_build_object(
                                'roundNo', 1,
                                'shipmentAt', "Shipment1At",
                                'completeAt', "Complete1At"
                            ) AS round_item
                        WHERE "Shipment1At" IS NOT NULL OR "Complete1At" IS NOT NULL

                        UNION ALL

                        SELECT
                            2 AS round_no,
                            jsonb_build_object(
                                'roundNo', 2,
                                'shipmentAt', "Shipment2At",
                                'completeAt', "Complete2At"
                            ) AS round_item
                        WHERE "Shipment2At" IS NOT NULL OR "Complete2At" IS NOT NULL
                    ) AS round_rows
                );
                """);

            migrationBuilder.DropIndex(
                name: "IX_OrderTimelineSnapshots_Complete1At",
                table: "OrderTimelineSnapshots");

            migrationBuilder.DropIndex(
                name: "IX_OrderTimelineSnapshots_Shipment1At",
                table: "OrderTimelineSnapshots");

            migrationBuilder.DropColumn(
                name: "Complete1At",
                table: "OrderTimelineSnapshots");

            migrationBuilder.DropColumn(
                name: "Complete2At",
                table: "OrderTimelineSnapshots");

            migrationBuilder.DropColumn(
                name: "Shipment1At",
                table: "OrderTimelineSnapshots");

            migrationBuilder.DropColumn(
                name: "Shipment2At",
                table: "OrderTimelineSnapshots");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ShipmentRoundsJson",
                table: "OrderTimelineSnapshots");

            migrationBuilder.AddColumn<DateTime>(
                name: "Complete1At",
                table: "OrderTimelineSnapshots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "Complete2At",
                table: "OrderTimelineSnapshots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "Shipment1At",
                table: "OrderTimelineSnapshots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "Shipment2At",
                table: "OrderTimelineSnapshots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderTimelineSnapshots_Complete1At",
                table: "OrderTimelineSnapshots",
                column: "Complete1At");

            migrationBuilder.CreateIndex(
                name: "IX_OrderTimelineSnapshots_Shipment1At",
                table: "OrderTimelineSnapshots",
                column: "Shipment1At");
        }
    }
}
