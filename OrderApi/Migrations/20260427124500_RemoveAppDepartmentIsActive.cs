using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260427124500_RemoveAppDepartmentIsActive")]
    public class RemoveAppDepartmentIsActive : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP INDEX IF EXISTS "IX_AppDepartments_IsActive";
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "AppDepartments"
                DROP COLUMN IF EXISTS "IsActive";
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "AppDepartments"
                ADD COLUMN IF NOT EXISTS "IsActive" boolean NOT NULL DEFAULT true;
                """);

            migrationBuilder.Sql("""
                CREATE INDEX IF NOT EXISTS "IX_AppDepartments_IsActive"
                ON "AppDepartments" ("IsActive");
                """);
        }
    }
}
