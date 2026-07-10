using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderSubOrderLifecycleFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ConfirmAt",
                table: "OrderSubOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConfirmByAuthUserKey",
                table: "OrderSubOrders",
                type: "text",
                nullable: false,
                defaultValue: string.Empty);

            migrationBuilder.AddColumn<int>(
                name: "ConfirmById",
                table: "OrderSubOrders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConfirmByName",
                table: "OrderSubOrders",
                type: "text",
                nullable: false,
                defaultValue: string.Empty);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelAt",
                table: "OrderSubOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancelByAuthUserKey",
                table: "OrderSubOrders",
                type: "text",
                nullable: false,
                defaultValue: string.Empty);

            migrationBuilder.AddColumn<int>(
                name: "CancelById",
                table: "OrderSubOrders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancelByName",
                table: "OrderSubOrders",
                type: "text",
                nullable: false,
                defaultValue: string.Empty);

            migrationBuilder.AddColumn<string>(
                name: "CancelReason",
                table: "OrderSubOrders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RejectAt",
                table: "OrderSubOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RejectByAuthUserKey",
                table: "OrderSubOrders",
                type: "text",
                nullable: false,
                defaultValue: string.Empty);

            migrationBuilder.AddColumn<int>(
                name: "RejectById",
                table: "OrderSubOrders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RejectByName",
                table: "OrderSubOrders",
                type: "text",
                nullable: false,
                defaultValue: string.Empty);

            migrationBuilder.AddColumn<string>(
                name: "RejectReason",
                table: "OrderSubOrders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TmsOrderNo",
                table: "OrderSubOrders",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ConfirmAt",
                table: "OrderSubOrders");

            migrationBuilder.DropColumn(
                name: "ConfirmByAuthUserKey",
                table: "OrderSubOrders");

            migrationBuilder.DropColumn(
                name: "ConfirmById",
                table: "OrderSubOrders");

            migrationBuilder.DropColumn(
                name: "ConfirmByName",
                table: "OrderSubOrders");

            migrationBuilder.DropColumn(
                name: "CancelAt",
                table: "OrderSubOrders");

            migrationBuilder.DropColumn(
                name: "CancelByAuthUserKey",
                table: "OrderSubOrders");

            migrationBuilder.DropColumn(
                name: "CancelById",
                table: "OrderSubOrders");

            migrationBuilder.DropColumn(
                name: "CancelByName",
                table: "OrderSubOrders");

            migrationBuilder.DropColumn(
                name: "CancelReason",
                table: "OrderSubOrders");

            migrationBuilder.DropColumn(
                name: "RejectAt",
                table: "OrderSubOrders");

            migrationBuilder.DropColumn(
                name: "RejectByAuthUserKey",
                table: "OrderSubOrders");

            migrationBuilder.DropColumn(
                name: "RejectById",
                table: "OrderSubOrders");

            migrationBuilder.DropColumn(
                name: "RejectByName",
                table: "OrderSubOrders");

            migrationBuilder.DropColumn(
                name: "RejectReason",
                table: "OrderSubOrders");

            migrationBuilder.DropColumn(
                name: "TmsOrderNo",
                table: "OrderSubOrders");
        }
    }
}
