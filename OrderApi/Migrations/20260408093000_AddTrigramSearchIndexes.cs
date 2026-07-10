using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20260408093000_AddTrigramSearchIndexes")]
public partial class AddTrigramSearchIndexes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE EXTENSION IF NOT EXISTS pg_trgm;
            """);

        migrationBuilder.Sql("""
            CREATE INDEX IF NOT EXISTS "IX_Orders_CreatedByName_Trgm"
            ON "Orders" USING GIN ("CreatedByName" gin_trgm_ops);
            """);

        migrationBuilder.Sql("""
            CREATE INDEX IF NOT EXISTS "IX_Orders_DropoffStation_Trgm"
            ON "Orders" USING GIN ("DropoffStation" gin_trgm_ops);
            """);

        migrationBuilder.Sql("""
            CREATE INDEX IF NOT EXISTS "IX_Orders_Line_Trgm"
            ON "Orders" USING GIN ("Line" gin_trgm_ops);
            """);

        migrationBuilder.Sql("""
            CREATE INDEX IF NOT EXISTS "IX_Orders_Model_Trgm"
            ON "Orders" USING GIN ("Model" gin_trgm_ops);
            """);

        migrationBuilder.Sql("""
            CREATE INDEX IF NOT EXISTS "IX_Orders_WONo_Trgm"
            ON "Orders" USING GIN ("WONo" gin_trgm_ops);
            """);

        migrationBuilder.Sql("""
            CREATE INDEX IF NOT EXISTS "IX_WorkOrders_Line_Trgm"
            ON "WorkOrders" USING GIN ("Line" gin_trgm_ops);
            """);

        migrationBuilder.Sql("""
            CREATE INDEX IF NOT EXISTS "IX_WorkOrders_Model_Trgm"
            ON "WorkOrders" USING GIN ("Model" gin_trgm_ops);
            """);

        migrationBuilder.Sql("""
            CREATE INDEX IF NOT EXISTS "IX_WorkOrders_WoNo_Trgm"
            ON "WorkOrders" USING GIN ("WoNo" gin_trgm_ops);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP INDEX IF EXISTS "IX_WorkOrders_WoNo_Trgm";
            """);

        migrationBuilder.Sql("""
            DROP INDEX IF EXISTS "IX_WorkOrders_Model_Trgm";
            """);

        migrationBuilder.Sql("""
            DROP INDEX IF EXISTS "IX_WorkOrders_Line_Trgm";
            """);

        migrationBuilder.Sql("""
            DROP INDEX IF EXISTS "IX_Orders_WONo_Trgm";
            """);

        migrationBuilder.Sql("""
            DROP INDEX IF EXISTS "IX_Orders_Model_Trgm";
            """);

        migrationBuilder.Sql("""
            DROP INDEX IF EXISTS "IX_Orders_Line_Trgm";
            """);

        migrationBuilder.Sql("""
            DROP INDEX IF EXISTS "IX_Orders_DropoffStation_Trgm";
            """);

        migrationBuilder.Sql("""
            DROP INDEX IF EXISTS "IX_Orders_CreatedByName_Trgm";
            """);
    }
}
