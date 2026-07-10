using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260427113000_RemoveAppLineDepartment")]
    public class RemoveAppLineDepartment : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP INDEX IF EXISTS "IX_AppLines_DepartmentId";
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "AppLines"
                DROP CONSTRAINT IF EXISTS "FK_AppLines_AppDepartments_DepartmentId";
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "AppLines"
                DROP COLUMN IF EXISTS "DepartmentId";
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "AppLines"
                ADD COLUMN IF NOT EXISTS "DepartmentId" integer NULL;
                """);

            migrationBuilder.Sql("""
                CREATE INDEX IF NOT EXISTS "IX_AppLines_DepartmentId"
                ON "AppLines" ("DepartmentId");
                """);

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1
                        FROM pg_constraint
                        WHERE conname = 'FK_AppLines_AppDepartments_DepartmentId'
                    ) THEN
                        ALTER TABLE "AppLines"
                        ADD CONSTRAINT "FK_AppLines_AppDepartments_DepartmentId"
                        FOREIGN KEY ("DepartmentId") REFERENCES "AppDepartments" ("Id")
                        ON DELETE SET NULL;
                    END IF;
                END $$;
                """);
        }
    }
}
