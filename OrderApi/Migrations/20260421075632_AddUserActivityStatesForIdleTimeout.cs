using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddUserActivityStatesForIdleTimeout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UserActivityStates",
                columns: table => new
                {
                    AuthUserKey = table.Column<string>(type: "text", nullable: false),
                    LastActivityAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserActivityStates", x => x.AuthUserKey);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserActivityStates_AuthUserKey",
                table: "UserActivityStates",
                column: "AuthUserKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserActivityStates_LastActivityAt",
                table: "UserActivityStates",
                column: "LastActivityAt");

            migrationBuilder.CreateIndex(
                name: "IX_UserActivityStates_UpdatedAt",
                table: "UserActivityStates",
                column: "UpdatedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserActivityStates");
        }
    }
}
