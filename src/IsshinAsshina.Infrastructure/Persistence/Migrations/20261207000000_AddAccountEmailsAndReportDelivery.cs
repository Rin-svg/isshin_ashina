using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IsshinAsshina.Infrastructure.Persistence.Migrations;

[DbContext(typeof(IsshinDbContext))]
[Migration("20261207000000_AddAccountEmailsAndReportDelivery")]
public sealed class AddAccountEmailsAndReportDelivery : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Email",
            table: "Users",
            type: "TEXT",
            maxLength: 254,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "EmailSentAtUtc",
            table: "DailyAiReports",
            type: "TEXT",
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "Email", table: "Users");
        migrationBuilder.DropColumn(name: "EmailSentAtUtc", table: "DailyAiReports");
    }
}
