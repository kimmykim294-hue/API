using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20260504123000_AddTotalDeliveryRoundsToOrderDailyOverviewSummary")]
public class AddTotalDeliveryRoundsToOrderDailyOverviewSummary : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "TotalDeliveryRounds",
            table: "OrderDailyOverviewSummaries",
            type: "integer",
            nullable: false,
            defaultValue: 0);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "TotalDeliveryRounds",
            table: "OrderDailyOverviewSummaries");
    }
}
