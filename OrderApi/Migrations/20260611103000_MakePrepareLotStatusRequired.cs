using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260611103000_MakePrepareLotStatusRequired")]
    public partial class MakePrepareLotStatusRequired : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "OrderSubItemPrepareLots"
                SET "Status" = 'PENDING'
                WHERE "Status" IS NULL OR btrim("Status") = '';
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "OrderSubItemPrepareLots"
                ALTER COLUMN "Status" SET DEFAULT 'PENDING';
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "OrderSubItemPrepareLots"
                ALTER COLUMN "Status" SET NOT NULL;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "OrderSubItemPrepareLots"
                ALTER COLUMN "Status" DROP NOT NULL;
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "OrderSubItemPrepareLots"
                ALTER COLUMN "Status" DROP DEFAULT;
                """);
        }
    }
}
