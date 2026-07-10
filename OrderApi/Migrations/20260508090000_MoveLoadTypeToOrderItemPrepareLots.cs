using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20260508090000_MoveLoadTypeToOrderItemPrepareLots")]
public class MoveLoadTypeToOrderItemPrepareLots : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "OrderItemPrepareLots"
            ADD COLUMN IF NOT EXISTS "LoadType" text;
            """);

        migrationBuilder.Sql("""
            ALTER TABLE "OrderItems"
            DROP COLUMN IF EXISTS "LoadType";
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "OrderItems"
            ADD COLUMN IF NOT EXISTS "LoadType" text;
            """);

        migrationBuilder.Sql("""
            ALTER TABLE "OrderItemPrepareLots"
            DROP COLUMN IF EXISTS "LoadType";
            """);
    }
}
