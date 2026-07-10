using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    [Migration("20260512093000_AddOrderIntegrationRequests")]
    public partial class AddOrderIntegrationRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrderIntegrationRequests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    RequestType = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    PayloadJson = table.Column<string>(type: "text", nullable: false),
                    AttemptCount = table.Column<int>(type: "integer", nullable: false),
                    LastErrorMessage = table.Column<string>(type: "text", nullable: true),
                    LockedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderIntegrationRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderIntegrationRequests_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderIntegrationRequests_CreatedAt",
                table: "OrderIntegrationRequests",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrderIntegrationRequests_LockedAt",
                table: "OrderIntegrationRequests",
                column: "LockedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OrderIntegrationRequests_OrderId_RequestType",
                table: "OrderIntegrationRequests",
                columns: new[] { "OrderId", "RequestType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderIntegrationRequests_Status",
                table: "OrderIntegrationRequests",
                column: "Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderIntegrationRequests");
        }
    }
}
