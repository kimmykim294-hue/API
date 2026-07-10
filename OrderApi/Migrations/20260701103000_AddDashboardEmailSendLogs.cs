using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace OrderApi.Migrations
{
    public partial class AddDashboardEmailSendLogs : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DashboardEmailSendLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ScheduleDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ReportDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Subject = table.Column<string>(type: "text", nullable: false),
                    ToEmails = table.Column<string>(type: "text", nullable: false),
                    CcEmails = table.Column<string>(type: "text", nullable: true),
                    SentAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DashboardEmailSendLogs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DashboardEmailSendLogs_ReportDate",
                table: "DashboardEmailSendLogs",
                column: "ReportDate");

            migrationBuilder.CreateIndex(
                name: "IX_DashboardEmailSendLogs_ScheduleDate",
                table: "DashboardEmailSendLogs",
                column: "ScheduleDate",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DashboardEmailSendLogs_SentAtUtc",
                table: "DashboardEmailSendLogs",
                column: "SentAtUtc");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DashboardEmailSendLogs");
        }
    }
}
