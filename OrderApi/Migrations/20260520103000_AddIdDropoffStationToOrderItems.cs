using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddIdDropoffStationToOrderItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "IdDropoffStation",
                table: "OrderItems",
                type: "integer",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "OrderItems" oi
                SET "IdDropoffStation" = o."IdDropoffStation"
                FROM "Orders" o
                WHERE oi."OrderId" = o."Id"
                  AND oi."IdDropoffStation" IS NULL
                  AND o."IdDropoffStation" IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IdDropoffStation",
                table: "OrderItems");
        }
    }
}
