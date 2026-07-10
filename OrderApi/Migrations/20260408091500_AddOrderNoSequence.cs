using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260408091500_AddOrderNoSequence")]
    public partial class AddOrderNoSequence : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<long>(
                name: "OrderNoSequence");

            migrationBuilder.Sql(
                """
                DO $$
                DECLARE
                    max_order_no bigint;
                BEGIN
                    SELECT MAX(((regexp_match("OrderNo", '^OD-(\d+)'))[1])::bigint)
                    INTO max_order_no
                    FROM "Orders";

                    IF max_order_no IS NULL OR max_order_no < 1 THEN
                        PERFORM setval('"OrderNoSequence"', 1, false);
                    ELSE
                        PERFORM setval('"OrderNoSequence"', max_order_no, true);
                    END IF;
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropSequence(
                name: "OrderNoSequence");
        }
    }
}
