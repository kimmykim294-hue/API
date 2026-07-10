using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20260507114500_AddTotalWeightToOrderItemPrepareLots")]
public class AddTotalWeightToOrderItemPrepareLots : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "OrderItemPrepareLots"
            ADD COLUMN IF NOT EXISTS "TotalWeight" numeric NOT NULL DEFAULT 0;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "OrderItemPrepareLots"
            DROP COLUMN IF EXISTS "TotalWeight";
            """);
    }
}
