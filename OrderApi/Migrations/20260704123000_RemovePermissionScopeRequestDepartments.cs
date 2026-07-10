using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260704123000_RemovePermissionScopeRequestDepartments")]
    public partial class RemovePermissionScopeRequestDepartments : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP INDEX IF EXISTS "IX_PermissionScopeRequests_TargetDepartmentName";

                ALTER TABLE "PermissionScopeRequests"
                    DROP COLUMN IF EXISTS "RequestedByDepartmentName",
                    DROP COLUMN IF EXISTS "TargetDepartmentName";
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "PermissionScopeRequests"
                    ADD COLUMN IF NOT EXISTS "RequestedByDepartmentName" text NOT NULL DEFAULT '',
                    ADD COLUMN IF NOT EXISTS "TargetDepartmentName" text NOT NULL DEFAULT '';

                CREATE INDEX IF NOT EXISTS "IX_PermissionScopeRequests_TargetDepartmentName"
                    ON "PermissionScopeRequests" ("TargetDepartmentName");
                """);
        }
    }
}
