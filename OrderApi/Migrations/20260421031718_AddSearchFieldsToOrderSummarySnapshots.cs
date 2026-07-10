using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddSearchFieldsToOrderSummarySnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Model",
                table: "OrderSummarySnapshots",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SearchText",
                table: "OrderSummarySnapshots",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "TmsDispatchRef",
                table: "OrderSummarySnapshots",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderSummarySnapshots_Model",
                table: "OrderSummarySnapshots",
                column: "Model");

            migrationBuilder.CreateIndex(
                name: "IX_OrderSummarySnapshots_TmsDispatchRef",
                table: "OrderSummarySnapshots",
                column: "TmsDispatchRef");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrderSummarySnapshots_Model",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropIndex(
                name: "IX_OrderSummarySnapshots_TmsDispatchRef",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "Model",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "SearchText",
                table: "OrderSummarySnapshots");

            migrationBuilder.DropColumn(
                name: "TmsDispatchRef",
                table: "OrderSummarySnapshots");
        }
    }
}
