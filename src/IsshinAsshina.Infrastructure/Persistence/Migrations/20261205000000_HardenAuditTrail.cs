using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IsshinAsshina.Infrastructure.Persistence.Migrations;

[DbContext(typeof(IsshinDbContext))]
[Migration("20261205000000_HardenAuditTrail")]
public sealed class HardenAuditTrail : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "IntegrityMac",
            table: "AuditLogEntries",
            type: "TEXT",
            maxLength: 64,
            nullable: false,
            defaultValue: "");
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(name: "IntegrityMac", table: "AuditLogEntries");
}
