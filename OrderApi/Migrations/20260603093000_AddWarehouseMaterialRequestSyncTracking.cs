using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class AddWarehouseMaterialRequestSyncTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "Orders" ADD COLUMN IF NOT EXISTS "WarehouseMaterialRequestSyncStatus" text NOT NULL DEFAULT 'Pending';
                ALTER TABLE "Orders" ADD COLUMN IF NOT EXISTS "WarehouseMaterialRequestSyncAttemptCount" integer NOT NULL DEFAULT 0;
                ALTER TABLE "Orders" ADD COLUMN IF NOT EXISTS "WarehouseMaterialRequestSyncLastError" text NULL;
                ALTER TABLE "Orders" ADD COLUMN IF NOT EXISTS "WarehouseMaterialRequestSyncLastAttemptAt" timestamp with time zone NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "Orders" DROP COLUMN IF EXISTS "WarehouseMaterialRequestSyncLastAttemptAt";
                ALTER TABLE "Orders" DROP COLUMN IF EXISTS "WarehouseMaterialRequestSyncLastError";
                ALTER TABLE "Orders" DROP COLUMN IF EXISTS "WarehouseMaterialRequestSyncAttemptCount";
                ALTER TABLE "Orders" DROP COLUMN IF EXISTS "WarehouseMaterialRequestSyncStatus";
                """);
        }
    }
}
