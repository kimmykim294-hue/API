using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(AppDbContext))]
    [Migration("20260522090000_AddOrderSubItemPrepareLots")]
    public partial class AddOrderSubItemPrepareLots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "BoxQty",
                table: "OrderSubItems",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "PrepareReason",
                table: "OrderSubItems",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "OrderSubItemPrepareLots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderSubItemId = table.Column<int>(type: "integer", nullable: false),
                    LotNo = table.Column<string>(type: "text", nullable: false),
                    PartNo = table.Column<string>(type: "text", nullable: false),
                    Qty = table.Column<decimal>(type: "numeric", nullable: false),
                    TotalWeight = table.Column<decimal>(type: "numeric", nullable: false),
                    Location = table.Column<string>(type: "text", nullable: true),
                    PickupLocation = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<string>(type: "text", nullable: true),
                    ShipmentId = table.Column<string>(type: "text", nullable: true),
                    ShipmentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeliveryBy = table.Column<string>(type: "text", nullable: true),
                    ReceivedBy = table.Column<string>(type: "text", nullable: true),
                    ReceivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RejectReason = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderSubItemPrepareLots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderSubItemPrepareLots_OrderSubItems_OrderSubItemId",
                        column: x => x.OrderSubItemId,
                        principalTable: "OrderSubItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubItemPrepareLots_LotNo",
                table: "OrderSubItemPrepareLots",
                column: "LotNo");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubItemPrepareLots_OrderSubItemId",
                table: "OrderSubItemPrepareLots",
                column: "OrderSubItemId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubItemPrepareLots_PartNo",
                table: "OrderSubItemPrepareLots",
                column: "PartNo");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubItemPrepareLots_ShipmentId",
                table: "OrderSubItemPrepareLots",
                column: "ShipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubItemPrepareLots_Status",
                table: "OrderSubItemPrepareLots",
                column: "Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderSubItemPrepareLots");

            migrationBuilder.DropColumn(
                name: "BoxQty",
                table: "OrderSubItems");

            migrationBuilder.DropColumn(
                name: "PrepareReason",
                table: "OrderSubItems");
        }
    }
}
