using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddPickupLocationMappingTimestamps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "PickupLocationMappings"
                ADD COLUMN IF NOT EXISTS "CreatedAt" timestamp with time zone NOT NULL DEFAULT now();
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "PickupLocationMappings"
                ADD COLUMN IF NOT EXISTS "UpdatedAt" timestamp with time zone NOT NULL DEFAULT now();
                """);

            migrationBuilder.Sql("""
                CREATE INDEX IF NOT EXISTS "IX_PickupLocationMappings_CreatedAt"
                ON "PickupLocationMappings" ("CreatedAt");
                """);

            migrationBuilder.Sql("""
                CREATE INDEX IF NOT EXISTS "IX_PickupLocationMappings_UpdatedAt"
                ON "PickupLocationMappings" ("UpdatedAt");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP INDEX IF EXISTS "IX_PickupLocationMappings_CreatedAt";
                """);

            migrationBuilder.Sql("""
                DROP INDEX IF EXISTS "IX_PickupLocationMappings_UpdatedAt";
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "PickupLocationMappings"
                DROP COLUMN IF EXISTS "CreatedAt";
                """);

            migrationBuilder.Sql("""
                ALTER TABLE "PickupLocationMappings"
                DROP COLUMN IF EXISTS "UpdatedAt";
                """);
        }
    }
}
