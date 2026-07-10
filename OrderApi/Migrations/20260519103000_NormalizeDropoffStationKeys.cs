using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260519103000_NormalizeDropoffStationKeys")]
    public partial class NormalizeDropoffStationKeys : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1
                        FROM information_schema.columns
                        WHERE table_name = 'Orders'
                          AND column_name = 'DropoffStation'
                    ) THEN
                        EXECUTE 'UPDATE "Orders"
                                 SET "DropoffStation" = UPPER(TRIM("DropoffStation"))
                                 WHERE "DropoffStation" IS NOT NULL
                                   AND "DropoffStation" <> UPPER(TRIM("DropoffStation"))';
                    END IF;

                    IF EXISTS (
                        SELECT 1
                        FROM information_schema.columns
                        WHERE table_name = 'OrderItems'
                          AND column_name = 'DropoffStation'
                    ) THEN
                        EXECUTE 'UPDATE "OrderItems"
                                 SET "DropoffStation" = UPPER(TRIM("DropoffStation"))
                                 WHERE "DropoffStation" IS NOT NULL
                                   AND "DropoffStation" <> UPPER(TRIM("DropoffStation"))';
                    END IF;

                    IF EXISTS (
                        SELECT 1
                        FROM information_schema.columns
                        WHERE table_name = 'OrderSummarySnapshots'
                          AND column_name = 'DropoffStation'
                    ) THEN
                        EXECUTE 'UPDATE "OrderSummarySnapshots"
                                 SET "DropoffStation" = UPPER(TRIM("DropoffStation"))
                                 WHERE "DropoffStation" IS NOT NULL
                                   AND "DropoffStation" <> UPPER(TRIM("DropoffStation"))';
                    END IF;

                    IF EXISTS (
                        SELECT 1
                        FROM information_schema.columns
                        WHERE table_name = 'OrderTimelineSnapshots'
                          AND column_name = 'DropoffStation'
                    ) THEN
                        EXECUTE 'UPDATE "OrderTimelineSnapshots"
                                 SET "DropoffStation" = UPPER(TRIM("DropoffStation"))
                                 WHERE "DropoffStation" IS NOT NULL
                                   AND "DropoffStation" <> UPPER(TRIM("DropoffStation"))';
                    END IF;
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
