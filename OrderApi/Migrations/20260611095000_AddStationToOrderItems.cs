using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260611095000_AddStationToOrderItems")]
    public partial class AddStationToOrderItems : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1
                        FROM information_schema.columns
                        WHERE table_name = 'OrderItems'
                          AND column_name = 'Station'
                    ) THEN
                        ALTER TABLE "OrderItems" ADD COLUMN "Station" text NOT NULL DEFAULT '';
                        UPDATE "OrderItems" oi
                        SET "Station" = o."Station"
                        FROM "Orders" o
                        WHERE oi."OrderId" = o."Id"
                          AND oi."Station" = '';
                    END IF;
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Station",
                table: "OrderItems");
        }
    }
}
