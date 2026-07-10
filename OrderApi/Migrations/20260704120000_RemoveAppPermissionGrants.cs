using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260704120000_RemoveAppPermissionGrants")]
    public partial class RemoveAppPermissionGrants : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppPermissionGrants");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppPermissionGrants",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsGranted = table.Column<bool>(type: "boolean", nullable: false),
                    PermissionKey = table.Column<string>(type: "text", nullable: false),
                    ScopeType = table.Column<string>(type: "text", nullable: false),
                    ScopeValue = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppPermissionGrants", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppPermissionGrants_PermissionKey",
                table: "AppPermissionGrants",
                column: "PermissionKey");

            migrationBuilder.CreateIndex(
                name: "IX_AppPermissionGrants_ScopeType",
                table: "AppPermissionGrants",
                column: "ScopeType");

            migrationBuilder.CreateIndex(
                name: "IX_AppPermissionGrants_ScopeType_ScopeValue_PermissionKey",
                table: "AppPermissionGrants",
                columns: new[] { "ScopeType", "ScopeValue", "PermissionKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppPermissionGrants_ScopeValue",
                table: "AppPermissionGrants",
                column: "ScopeValue");
        }
    }
}
