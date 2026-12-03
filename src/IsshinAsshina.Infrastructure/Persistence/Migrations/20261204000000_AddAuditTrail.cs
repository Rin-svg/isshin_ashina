using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using IsshinAsshina.Infrastructure.Persistence;

#nullable disable

namespace IsshinAsshina.Infrastructure.Persistence.Migrations;

[DbContext(typeof(IsshinDbContext))]
[Migration("20261204000000_AddAuditTrail")]
public sealed class AddAuditTrail : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AuditLogEntries",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                ActorUserId = table.Column<Guid>(type: "TEXT", nullable: true),
                Action = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                EntityType = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                EntityId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                PreviousHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                EntryHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogEntries", row => row.Id);
                table.CheckConstraint(
                    "CK_AuditLog_HashLengths",
                    "\"EntryHash\" GLOB '[0-9A-F]*' AND length(\"EntryHash\") = 64 "
                    + "AND \"PreviousHash\" GLOB '[0-9A-F]*' AND length(\"PreviousHash\") = 64");
            });

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogEntries_PreviousHash",
            table: "AuditLogEntries",
            column: "PreviousHash",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable(name: "AuditLogEntries");
}
