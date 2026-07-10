using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddPickupLocationMappings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PickupLocationMappings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    WarehouseLocationCode = table.Column<string>(type: "text", nullable: false),
                    PickupLocationName = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PickupLocationMappings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PickupLocationMappings_WarehouseLocationCode",
                table: "PickupLocationMappings",
                column: "WarehouseLocationCode",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PickupLocationMappings");
        }
    }
}
