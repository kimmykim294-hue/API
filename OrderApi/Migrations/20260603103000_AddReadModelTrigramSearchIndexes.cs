using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260603103000_AddReadModelTrigramSearchIndexes")]
    public partial class AddReadModelTrigramSearchIndexes : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS pg_trgm;", suppressTransaction: true);

            migrationBuilder.Sql(
                """CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderSummarySnapshots_SearchText_trgm" ON "OrderSummarySnapshots" USING gin ("SearchText" gin_trgm_ops);""",
                suppressTransaction: true);

            migrationBuilder.Sql(
                """CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderSubOrders_SubOrderNo_trgm" ON "OrderSubOrders" USING gin ("SubOrderNo" gin_trgm_ops);""",
                suppressTransaction: true);

            migrationBuilder.Sql(
                """CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderSubOrders_SourceLocation_trgm" ON "OrderSubOrders" USING gin ("SourceLocation" gin_trgm_ops);""",
                suppressTransaction: true);

            migrationBuilder.Sql(
                """CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderSubItems_MaterialNo_trgm" ON "OrderSubItems" USING gin ("MaterialNo" gin_trgm_ops);""",
                suppressTransaction: true);

            migrationBuilder.Sql(
                """CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderSubItems_MaterialDes_trgm" ON "OrderSubItems" USING gin ("MaterialDes" gin_trgm_ops);""",
                suppressTransaction: true);

            migrationBuilder.Sql(
                """CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderNotifications_OrderNo_trgm" ON "OrderNotifications" USING gin ("OrderNo" gin_trgm_ops);""",
                suppressTransaction: true);

            migrationBuilder.Sql(
                """CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderNotifications_ShipmentId_trgm" ON "OrderNotifications" USING gin ("ShipmentId" gin_trgm_ops);""",
                suppressTransaction: true);

            migrationBuilder.Sql(
                """CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderNotifications_MaterialDes_trgm" ON "OrderNotifications" USING gin ("MaterialDes" gin_trgm_ops);""",
                suppressTransaction: true);

            migrationBuilder.Sql(
                """CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderNotifications_Title_trgm" ON "OrderNotifications" USING gin ("Title" gin_trgm_ops);""",
                suppressTransaction: true);

            migrationBuilder.Sql(
                """CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderNotifications_Message_trgm" ON "OrderNotifications" USING gin ("Message" gin_trgm_ops);""",
                suppressTransaction: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP INDEX CONCURRENTLY IF EXISTS "IX_OrderNotifications_Message_trgm";""", suppressTransaction: true);
            migrationBuilder.Sql("""DROP INDEX CONCURRENTLY IF EXISTS "IX_OrderNotifications_Title_trgm";""", suppressTransaction: true);
            migrationBuilder.Sql("""DROP INDEX CONCURRENTLY IF EXISTS "IX_OrderNotifications_MaterialDes_trgm";""", suppressTransaction: true);
            migrationBuilder.Sql("""DROP INDEX CONCURRENTLY IF EXISTS "IX_OrderNotifications_ShipmentId_trgm";""", suppressTransaction: true);
            migrationBuilder.Sql("""DROP INDEX CONCURRENTLY IF EXISTS "IX_OrderNotifications_OrderNo_trgm";""", suppressTransaction: true);
            migrationBuilder.Sql("""DROP INDEX CONCURRENTLY IF EXISTS "IX_OrderSubItems_MaterialDes_trgm";""", suppressTransaction: true);
            migrationBuilder.Sql("""DROP INDEX CONCURRENTLY IF EXISTS "IX_OrderSubItems_MaterialNo_trgm";""", suppressTransaction: true);
            migrationBuilder.Sql("""DROP INDEX CONCURRENTLY IF EXISTS "IX_OrderSubOrders_SourceLocation_trgm";""", suppressTransaction: true);
            migrationBuilder.Sql("""DROP INDEX CONCURRENTLY IF EXISTS "IX_OrderSubOrders_SubOrderNo_trgm";""", suppressTransaction: true);
            migrationBuilder.Sql("""DROP INDEX CONCURRENTLY IF EXISTS "IX_OrderSummarySnapshots_SearchText_trgm";""", suppressTransaction: true);
        }
    }
}
