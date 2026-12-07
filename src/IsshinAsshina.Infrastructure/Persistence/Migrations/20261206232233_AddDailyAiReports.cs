using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IsshinAsshina.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDailyAiReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DailyAiReports",
                columns: table => new
                {
                    ReportDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    GeneratedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Content = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DailyAiReports", x => x.ReportDate);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DailyAiReports");
        }
    }
}
