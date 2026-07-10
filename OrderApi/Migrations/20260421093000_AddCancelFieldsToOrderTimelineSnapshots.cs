using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260421093000_AddCancelFieldsToOrderTimelineSnapshots")]
    public partial class AddCancelFieldsToOrderTimelineSnapshots : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CancelAt",
                table: "OrderTimelineSnapshots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancelByName",
                table: "OrderTimelineSnapshots",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "CancelReason",
                table: "OrderTimelineSnapshots",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_OrderTimelineSnapshots_CancelAt",
                table: "OrderTimelineSnapshots",
                column: "CancelAt");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrderTimelineSnapshots_CancelAt",
                table: "OrderTimelineSnapshots");

            migrationBuilder.DropColumn(
                name: "CancelAt",
                table: "OrderTimelineSnapshots");

            migrationBuilder.DropColumn(
                name: "CancelByName",
                table: "OrderTimelineSnapshots");

            migrationBuilder.DropColumn(
                name: "CancelReason",
                table: "OrderTimelineSnapshots");
        }
    }
}
