using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260421103000_AddOrderSummarySnapshots")]
    public partial class AddOrderSummarySnapshots : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrderSummarySnapshots",
                columns: table => new
                {
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    CurrentStatus = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedByAuthUserKey = table.Column<string>(type: "text", nullable: false),
                    Line = table.Column<string>(type: "text", nullable: false),
                    DropoffStation = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderSummarySnapshots", x => x.OrderId);
                    table.ForeignKey(
                        name: "FK_OrderSummarySnapshots_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderSummarySnapshots_CreatedAt",
                table: "OrderSummarySnapshots",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSummarySnapshots_CreatedByAuthUserKey",
                table: "OrderSummarySnapshots",
                column: "CreatedByAuthUserKey");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSummarySnapshots_CurrentStatus",
                table: "OrderSummarySnapshots",
                column: "CurrentStatus");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSummarySnapshots_DropoffStation",
                table: "OrderSummarySnapshots",
                column: "DropoffStation");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSummarySnapshots_Line",
                table: "OrderSummarySnapshots",
                column: "Line");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSummarySnapshots_UpdatedAt",
                table: "OrderSummarySnapshots",
                column: "UpdatedAt");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderSummarySnapshots");
        }
    }
}
