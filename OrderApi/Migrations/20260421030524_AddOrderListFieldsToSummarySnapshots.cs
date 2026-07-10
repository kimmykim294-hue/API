using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderListFieldsToSummarySnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CancelAt",
                table: "OrderSummarySnapshots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancelByName",
                table: "OrderSummarySnapshots",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancelReason",
                table: "OrderSummarySnapshots",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CompleteRoundCount",
                table: "OrderSummarySnapshots",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "CreatedByName",
                table: "OrderSummarySnapshots",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "IdDropoffStation",
                table: "OrderSummarySnapshots",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OrderNo",
                table: "OrderSummarySnapshots",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "PreparingAt",
                table: "OrderSummarySnapshots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreparingByName",
                table: "OrderSummarySnapshots",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ShipmentRoundCount",
                table: "OrderSummarySnapshots",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ShipmentRoundsJson",
                table: "OrderSummarySnapshots",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "TimeToUse",
                table: "OrderSummarySnapshots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WONo",
                table: "OrderSummarySnapshots",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSummarySnapshots_OrderNo",
                table: "OrderSummarySnapshots",
                column: "OrderNo");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSummarySnapshots_TimeToUse",
                table: "OrderSummarySnapshots",
                column: "TimeToUse");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSummarySnapshots_WONo",
                table: "OrderSummarySnapshots",
                column: "WONo");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrderSummarySnapshots_OrderNo",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropIndex(
                name: "IX_OrderSummarySnapshots_TimeToUse",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropIndex(
                name: "IX_OrderSummarySnapshots_WONo",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "CancelAt",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "CancelByName",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "CancelReason",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "CompleteRoundCount",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "CreatedByName",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "IdDropoffStation",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "OrderNo",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "PreparingAt",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "PreparingByName",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "ShipmentRoundCount",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "ShipmentRoundsJson",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "TimeToUse",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "WONo",
                table: "OrderSummarySnapshots");
        }
    }
}
