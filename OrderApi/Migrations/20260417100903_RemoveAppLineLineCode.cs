using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class RemoveAppLineLineCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppLines_LineCode",
                table: "AppLines");

            migrationBuilder.DropColumn(
                name: "LineCode",
                table: "AppLines");

            migrationBuilder.CreateIndex(
                name: "IX_AppLines_LineName",
                table: "AppLines",
                column: "LineName",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppLines_LineName",
                table: "AppLines");

            migrationBuilder.AddColumn<string>(
                name: "LineCode",
                table: "AppLines",
                type: "text",
                nullable: false,
                defaultValue: string.Empty);

            migrationBuilder.CreateIndex(
                name: "IX_AppLines_LineCode",
                table: "AppLines",
                column: "LineCode",
                unique: true);
        }
    }
}
