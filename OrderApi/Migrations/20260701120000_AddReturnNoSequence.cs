using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260701120000_AddReturnNoSequence")]
    public partial class AddReturnNoSequence : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<long>(
                name: "ReturnNoSequence");

            migrationBuilder.Sql(
                """
                DO $$
                BEGIN
                    PERFORM setval('"ReturnNoSequence"', 1, false);
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropSequence(
                name: "ReturnNoSequence");
        }
    }
}
