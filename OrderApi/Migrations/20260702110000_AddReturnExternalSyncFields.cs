using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260702110000_AddReturnExternalSyncFields")]
    public partial class AddReturnExternalSyncFields : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DropoffReturnId",
                table: "ReturnOrders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ExternalSyncAttemptCount",
                table: "ReturnOrders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ExternalAssignPayloadJson",
                table: "ReturnOrders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalSyncError",
                table: "ReturnOrders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExternalSyncLastAttemptAt",
                table: "ReturnOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalSyncStatus",
                table: "ReturnOrders",
                type: "text",
                nullable: false,
                defaultValue: "PENDING");

            migrationBuilder.AddColumn<string>(
                name: "ExternalSyncStep",
                table: "ReturnOrders",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "WarehouseAssignedAt",
                table: "ReturnOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOrders_DropoffReturnId",
                table: "ReturnOrders",
                column: "DropoffReturnId");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOrders_ExternalSyncStatus",
                table: "ReturnOrders",
                column: "ExternalSyncStatus");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOrders_ExternalSyncStep",
                table: "ReturnOrders",
                column: "ExternalSyncStep");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ReturnOrders_DropoffReturnId",
                table: "ReturnOrders");

            migrationBuilder.DropIndex(
                name: "IX_ReturnOrders_ExternalSyncStatus",
                table: "ReturnOrders");

            migrationBuilder.DropIndex(
                name: "IX_ReturnOrders_ExternalSyncStep",
                table: "ReturnOrders");

            migrationBuilder.DropColumn(
                name: "DropoffReturnId",
                table: "ReturnOrders");

            migrationBuilder.DropColumn(
                name: "ExternalAssignPayloadJson",
                table: "ReturnOrders");

            migrationBuilder.DropColumn(
                name: "ExternalSyncAttemptCount",
                table: "ReturnOrders");

            migrationBuilder.DropColumn(
                name: "ExternalSyncError",
                table: "ReturnOrders");

            migrationBuilder.DropColumn(
                name: "ExternalSyncLastAttemptAt",
                table: "ReturnOrders");

            migrationBuilder.DropColumn(
                name: "ExternalSyncStatus",
                table: "ReturnOrders");

            migrationBuilder.DropColumn(
                name: "ExternalSyncStep",
                table: "ReturnOrders");

            migrationBuilder.DropColumn(
                name: "WarehouseAssignedAt",
                table: "ReturnOrders");
        }
    }
}
