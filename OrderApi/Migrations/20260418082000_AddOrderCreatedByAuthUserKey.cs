using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(AppDbContext))]
    [Migration("20260418082000_AddOrderCreatedByAuthUserKey")]
    public partial class AddOrderCreatedByAuthUserKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CreatedByAuthUserKey",
                table: "Orders",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_CreatedByAuthUserKey",
                table: "Orders",
                column: "CreatedByAuthUserKey");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Orders_CreatedByAuthUserKey",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CreatedByAuthUserKey",
                table: "Orders");
        }
    }
}
