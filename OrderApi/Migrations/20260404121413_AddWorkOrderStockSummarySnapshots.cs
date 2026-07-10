using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkOrderStockSummarySnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "RemainingQtySum",
                table: "WorkOrders",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalConsumedQtySum",
                table: "WorkOrders",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalWoQtySum",
                table: "WorkOrders",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrders_RemainingQtySum",
                table: "WorkOrders",
                column: "RemainingQtySum");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WorkOrders_RemainingQtySum",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "RemainingQtySum",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "TotalConsumedQtySum",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "TotalWoQtySum",
                table: "WorkOrders");
        }
    }
}
