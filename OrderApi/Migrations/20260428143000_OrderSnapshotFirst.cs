using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    [Migration("20260428143000_OrderSnapshotFirst")]
    public partial class OrderSnapshotFirst : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Orders_WorkOrders_WorkOrderId",
                table: "Orders");

            migrationBuilder.AlterColumn<int>(
                name: "WorkOrderId",
                table: "Orders",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_WorkOrders_WorkOrderId",
                table: "Orders",
                column: "WorkOrderId",
                principalTable: "WorkOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddColumn<int>(
                name: "WorkOrderMaterialSnapshotId",
                table: "OrderItems",
                type: "integer",
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "OrderItems"
                SET "WorkOrderMaterialSnapshotId" = "WorkOrderMaterialId"
                WHERE "WorkOrderMaterialId" IS NOT NULL;
                """);

            migrationBuilder.AlterColumn<int>(
                name: "WorkOrderMaterialSnapshotId",
                table: "OrderItems",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.DropForeignKey(
                name: "FK_OrderItems_WorkOrderMaterials_WorkOrderMaterialId",
                table: "OrderItems");

            migrationBuilder.AlterColumn<int>(
                name: "WorkOrderMaterialId",
                table: "OrderItems",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddForeignKey(
                name: "FK_OrderItems_WorkOrderMaterials_WorkOrderMaterialId",
                table: "OrderItems",
                column: "WorkOrderMaterialId",
                principalTable: "WorkOrderMaterials",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Orders_WorkOrders_WorkOrderId",
                table: "Orders");

            migrationBuilder.DropForeignKey(
                name: "FK_OrderItems_WorkOrderMaterials_WorkOrderMaterialId",
                table: "OrderItems");

            migrationBuilder.AlterColumn<int>(
                name: "WorkOrderMaterialId",
                table: "OrderItems",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "WorkOrderId",
                table: "Orders",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_WorkOrders_WorkOrderId",
                table: "Orders",
                column: "WorkOrderId",
                principalTable: "WorkOrders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.DropColumn(
                name: "WorkOrderMaterialSnapshotId",
                table: "OrderItems");

            migrationBuilder.AddForeignKey(
                name: "FK_OrderItems_WorkOrderMaterials_WorkOrderMaterialId",
                table: "OrderItems",
                column: "WorkOrderMaterialId",
                principalTable: "WorkOrderMaterials",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
