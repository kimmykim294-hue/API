using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using OrderApi.Data;

#nullable disable

namespace OrderApi.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260504090000_AddOrderStepLogActorSnapshot")]
    public class AddOrderStepLogActorSnapshot : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ActionByAuthUserKey",
                table: "OrderStepLogs",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ActionByDepartmentName",
                table: "OrderStepLogs",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ActionByRoleName",
                table: "OrderStepLogs",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_OrderStepLogs_ActionByAuthUserKey",
                table: "OrderStepLogs",
                column: "ActionByAuthUserKey");

            migrationBuilder.CreateIndex(
                name: "IX_OrderStepLogs_ActionByDepartmentName",
                table: "OrderStepLogs",
                column: "ActionByDepartmentName");

            migrationBuilder.CreateIndex(
                name: "IX_OrderStepLogs_ActionByRoleName",
                table: "OrderStepLogs",
                column: "ActionByRoleName");

            migrationBuilder.CreateIndex(
                name: "IX_OrderStepLogs_ActionByAuthUserKey_StepAt",
                table: "OrderStepLogs",
                columns: new[] { "ActionByAuthUserKey", "StepAt" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrderStepLogs_ActionByAuthUserKey",
                table: "OrderStepLogs");

            migrationBuilder.DropIndex(
                name: "IX_OrderStepLogs_ActionByDepartmentName",
                table: "OrderStepLogs");

            migrationBuilder.DropIndex(
                name: "IX_OrderStepLogs_ActionByRoleName",
                table: "OrderStepLogs");

            migrationBuilder.DropIndex(
                name: "IX_OrderStepLogs_ActionByAuthUserKey_StepAt",
                table: "OrderStepLogs");

            migrationBuilder.DropColumn(
                name: "ActionByAuthUserKey",
                table: "OrderStepLogs");

            migrationBuilder.DropColumn(
                name: "ActionByDepartmentName",
                table: "OrderStepLogs");

            migrationBuilder.DropColumn(
                name: "ActionByRoleName",
                table: "OrderStepLogs");
        }
    }
}
