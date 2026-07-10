using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260619095500_AddUpdatedAtToOrders")]
    public partial class AddUpdatedAtToOrders : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1
                        FROM information_schema.columns
                        WHERE table_name = 'Orders'
                          AND column_name = 'UpdatedAt'
                    ) THEN
                        ALTER TABLE "Orders" ADD COLUMN "UpdatedAt" timestamp with time zone NOT NULL DEFAULT NOW();
                    END IF;

                    UPDATE "Orders"
                    SET "UpdatedAt" = COALESCE("UpdatedAt", "CreatedAt", NOW())
                    WHERE "UpdatedAt" IS NULL;
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Orders");
        }
    }
}
