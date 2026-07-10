using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class RenameOrderTmsDispatchToTmsOrderNo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Orders_TmsDispatchLastSyncAt",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TmsDispatchSyncStatus",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "TmsDispatchLastError",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "TmsDispatchLastSyncAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "TmsDispatchSyncStatus",
                table: "Orders");

            migrationBuilder.RenameColumn(
                name: "TmsDispatchRef",
                table: "Orders",
                newName: "TmsOrderNo");

            migrationBuilder.RenameIndex(
                name: "IX_Orders_TmsDispatchRef",
                table: "Orders",
                newName: "IX_Orders_TmsOrderNo");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "TmsOrderNo",
                table: "Orders",
                newName: "TmsDispatchRef");

            migrationBuilder.RenameIndex(
                name: "IX_Orders_TmsOrderNo",
                table: "Orders",
                newName: "IX_Orders_TmsDispatchRef");

            migrationBuilder.AddColumn<string>(
                name: "TmsDispatchLastError",
                table: "Orders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TmsDispatchLastSyncAt",
                table: "Orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TmsDispatchSyncStatus",
                table: "Orders",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TmsDispatchLastSyncAt",
                table: "Orders",
                column: "TmsDispatchLastSyncAt");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TmsDispatchSyncStatus",
                table: "Orders",
                column: "TmsDispatchSyncStatus");
        }
    }
}
