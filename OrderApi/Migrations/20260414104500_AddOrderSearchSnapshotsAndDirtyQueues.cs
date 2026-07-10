using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(AppDbContext))]
    [Migration("20260414104500_AddOrderSearchSnapshotsAndDirtyQueues")]
    public partial class AddOrderSearchSnapshotsAndDirtyQueues : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrderReadModelRefreshQueues",
                columns: table => new
                {
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    EnqueuedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderReadModelRefreshQueues", x => x.OrderId);
                    table.ForeignKey(
                        name: "FK_OrderReadModelRefreshQueues_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OrderSearchSnapshots",
                columns: table => new
                {
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    SearchText = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderSearchSnapshots", x => x.OrderId);
                    table.ForeignKey(
                        name: "FK_OrderSearchSnapshots_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WorkOrderSummaryRefreshQueues",
                columns: table => new
                {
                    WorkOrderId = table.Column<int>(type: "integer", nullable: false),
                    EnqueuedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkOrderSummaryRefreshQueues", x => x.WorkOrderId);
                    table.ForeignKey(
                        name: "FK_WorkOrderSummaryRefreshQueues_WorkOrders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "WorkOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderReadModelRefreshQueues_EnqueuedAt",
                table: "OrderReadModelRefreshQueues",
                column: "EnqueuedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrderReadModelRefreshQueues_UpdatedAt",
                table: "OrderReadModelRefreshQueues",
                column: "UpdatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSearchSnapshots_UpdatedAt",
                table: "OrderSearchSnapshots",
                column: "UpdatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderSummaryRefreshQueues_EnqueuedAt",
                table: "WorkOrderSummaryRefreshQueues",
                column: "EnqueuedAt");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderSummaryRefreshQueues_UpdatedAt",
                table: "WorkOrderSummaryRefreshQueues",
                column: "UpdatedAt");

            migrationBuilder.Sql(
                """
                CREATE EXTENSION IF NOT EXISTS pg_trgm;
                CREATE INDEX IF NOT EXISTS "IX_OrderSearchSnapshots_SearchText_Trgm"
                ON "OrderSearchSnapshots" USING GIN ("SearchText" gin_trgm_ops);
                """);

            migrationBuilder.Sql(
                """
                INSERT INTO "OrderReadModelRefreshQueues" ("OrderId", "EnqueuedAt", "UpdatedAt")
                SELECT "Id", NOW(), NOW()
                FROM "Orders"
                ON CONFLICT ("OrderId") DO NOTHING;

                INSERT INTO "WorkOrderSummaryRefreshQueues" ("WorkOrderId", "EnqueuedAt", "UpdatedAt")
                SELECT "Id", NOW(), NOW()
                FROM "WorkOrders"
                ON CONFLICT ("WorkOrderId") DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP INDEX IF EXISTS "IX_OrderSearchSnapshots_SearchText_Trgm";""");

            migrationBuilder.DropTable(
                name: "OrderReadModelRefreshQueues");

            migrationBuilder.DropTable(
                name: "OrderSearchSnapshots");

            migrationBuilder.DropTable(
                name: "WorkOrderSummaryRefreshQueues");
        }
    }
}
