using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace OrderApi.Migrations
{
    public partial class AddOrderCreateIdempotencies : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrderCreateIdempotencies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RequesterKey = table.Column<string>(type: "text", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "text", nullable: false),
                    RequestHash = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    OrderId = table.Column<int>(type: "integer", nullable: true),
                    ErrorMessage = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderCreateIdempotencies", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderCreateIdempotencies_OrderId",
                table: "OrderCreateIdempotencies",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderCreateIdempotencies_RequesterKey_IdempotencyKey",
                table: "OrderCreateIdempotencies",
                columns: new[] { "RequesterKey", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderCreateIdempotencies_Status",
                table: "OrderCreateIdempotencies",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_OrderCreateIdempotencies_UpdatedAt",
                table: "OrderCreateIdempotencies",
                column: "UpdatedAt");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderCreateIdempotencies");
        }
    }
}
