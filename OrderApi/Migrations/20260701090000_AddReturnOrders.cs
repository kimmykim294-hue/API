using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddReturnOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ReturnOrders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ReturnNo = table.Column<string>(type: "text", nullable: false),
                    PickupReturn = table.Column<string>(type: "text", nullable: false),
                    DropoffReturn = table.Column<string>(type: "text", nullable: false),
                    TimeToUseReturn = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReasonReturn = table.Column<string>(type: "text", nullable: true),
                    CurrentStatus = table.Column<string>(type: "text", nullable: false),
                    CreatedReturnById = table.Column<int>(type: "integer", nullable: true),
                    CreatedReturnByAuthUserKey = table.Column<string>(type: "text", nullable: false),
                    CreatedReturnByName = table.Column<string>(type: "text", nullable: false),
                    CreatedReturnAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ConfirmReturnById = table.Column<int>(type: "integer", nullable: true),
                    ConfirmReturnByAuthUserKey = table.Column<string>(type: "text", nullable: false),
                    ConfirmReturnByName = table.Column<string>(type: "text", nullable: false),
                    ConfirmReturnAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IntransitReturnById = table.Column<int>(type: "integer", nullable: true),
                    IntransitReturnByAuthUserKey = table.Column<string>(type: "text", nullable: false),
                    IntransitReturnByName = table.Column<string>(type: "text", nullable: false),
                    IntransitReturnAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TakeoutReturnAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ArriveReturnAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReceiveReturnById = table.Column<int>(type: "integer", nullable: true),
                    ReceiveReturnByAuthUserKey = table.Column<string>(type: "text", nullable: false),
                    ReceiveReturnByName = table.Column<string>(type: "text", nullable: false),
                    ReceiveReturnAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReturnOrders", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ReturnOrderLots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ReturnOrderId = table.Column<int>(type: "integer", nullable: false),
                    OriginalPrepareLotId = table.Column<int>(type: "integer", nullable: false),
                    LotNo = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReturnOrderLots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReturnOrderLots_OrderSubItemPrepareLots_OriginalPrepareLotId",
                        column: x => x.OriginalPrepareLotId,
                        principalTable: "OrderSubItemPrepareLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReturnOrderLots_ReturnOrders_ReturnOrderId",
                        column: x => x.ReturnOrderId,
                        principalTable: "ReturnOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOrderLots_LotNo",
                table: "ReturnOrderLots",
                column: "LotNo");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOrderLots_OriginalPrepareLotId",
                table: "ReturnOrderLots",
                column: "OriginalPrepareLotId");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOrderLots_ReturnOrderId",
                table: "ReturnOrderLots",
                column: "ReturnOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOrderLots_ReturnOrderId_OriginalPrepareLotId",
                table: "ReturnOrderLots",
                columns: new[] { "ReturnOrderId", "OriginalPrepareLotId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOrders_CreatedReturnAt",
                table: "ReturnOrders",
                column: "CreatedReturnAt");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOrders_CreatedReturnByAuthUserKey",
                table: "ReturnOrders",
                column: "CreatedReturnByAuthUserKey");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOrders_CurrentStatus",
                table: "ReturnOrders",
                column: "CurrentStatus");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOrders_DropoffReturn",
                table: "ReturnOrders",
                column: "DropoffReturn");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOrders_PickupReturn",
                table: "ReturnOrders",
                column: "PickupReturn");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOrders_ReturnNo",
                table: "ReturnOrders",
                column: "ReturnNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOrders_TimeToUseReturn",
                table: "ReturnOrders",
                column: "TimeToUseReturn");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReturnOrderLots");

            migrationBuilder.DropTable(
                name: "ReturnOrders");
        }
    }
}
