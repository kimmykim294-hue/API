using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderSubTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrderSubOrders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    SubOrderNo = table.Column<string>(type: "text", nullable: false),
                    SourceLocation = table.Column<string>(type: "text", nullable: false),
                    PrepareArea = table.Column<string>(type: "text", nullable: false),
                    CurrentStatus = table.Column<string>(type: "text", nullable: false),
                    PreparingById = table.Column<int>(type: "integer", nullable: true),
                    PreparingByAuthUserKey = table.Column<string>(type: "text", nullable: false),
                    PreparingByName = table.Column<string>(type: "text", nullable: false),
                    PreparingAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ShipmentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CompleteAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderSubOrders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderSubOrders_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OrderSubItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderSubOrderId = table.Column<int>(type: "integer", nullable: false),
                    OrderItemId = table.Column<int>(type: "integer", nullable: false),
                    MaterialNo = table.Column<string>(type: "text", nullable: false),
                    MaterialDes = table.Column<string>(type: "text", nullable: false),
                    Unit = table.Column<string>(type: "text", nullable: false),
                    LotNo = table.Column<string>(type: "text", nullable: true),
                    SourceLocation = table.Column<string>(type: "text", nullable: true),
                    PickupLocation = table.Column<string>(type: "text", nullable: true),
                    QtyRequest = table.Column<decimal>(type: "numeric", nullable: false),
                    QtyPrepare = table.Column<decimal>(type: "numeric", nullable: false),
                    QtyReceive = table.Column<decimal>(type: "numeric", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderSubItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderSubItems_OrderItems_OrderItemId",
                        column: x => x.OrderItemId,
                        principalTable: "OrderItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrderSubItems_OrderSubOrders_OrderSubOrderId",
                        column: x => x.OrderSubOrderId,
                        principalTable: "OrderSubOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubItems_LotNo",
                table: "OrderSubItems",
                column: "LotNo");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubItems_MaterialNo",
                table: "OrderSubItems",
                column: "MaterialNo");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubItems_OrderItemId",
                table: "OrderSubItems",
                column: "OrderItemId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubItems_OrderSubOrderId",
                table: "OrderSubItems",
                column: "OrderSubOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubItems_SourceLocation",
                table: "OrderSubItems",
                column: "SourceLocation");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubOrders_CreatedAt",
                table: "OrderSubOrders",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubOrders_CurrentStatus",
                table: "OrderSubOrders",
                column: "CurrentStatus");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubOrders_OrderId",
                table: "OrderSubOrders",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubOrders_PrepareArea",
                table: "OrderSubOrders",
                column: "PrepareArea");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubOrders_SourceLocation",
                table: "OrderSubOrders",
                column: "SourceLocation");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSubOrders_SubOrderNo",
                table: "OrderSubOrders",
                column: "SubOrderNo",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderSubItems");

            migrationBuilder.DropTable(
                name: "OrderSubOrders");
        }
    }
}
