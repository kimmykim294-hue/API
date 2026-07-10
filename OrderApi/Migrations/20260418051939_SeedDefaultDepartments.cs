using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderApi.Migrations
{
    /// <inheritdoc />
    public partial class SeedDefaultDepartments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "AppDepartments",
                columns: new[] { "Id", "DepartmentName", "IsActive", "CreatedAt", "UpdatedAt" },
                values: new object[,]
                {
                    { 1, "IE", true, DateTime.UtcNow, null },
                    { 2, "Production", true, DateTime.UtcNow, null },
                    { 3, "Busrun", true, DateTime.UtcNow, null }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "AppDepartments",
                keyColumn: "Id",
                keyValues: new object[] { 1, 2, 3 });
        }
    }
}
