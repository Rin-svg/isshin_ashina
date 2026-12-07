using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IsshinAsshina.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditLogTimestampTicks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider.Contains("MySql", StringComparison.OrdinalIgnoreCase))
            {
                migrationBuilder.Sql(
                    "ALTER TABLE `AuditLogEntries` ADD COLUMN `OccurredAtUtcTicks` BIGINT NULL;");
                return;
            }

            migrationBuilder.AddColumn<long>(
                name: "OccurredAtUtcTicks",
                table: "AuditLogEntries",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider.Contains("MySql", StringComparison.OrdinalIgnoreCase))
            {
                migrationBuilder.Sql(
                    "ALTER TABLE `AuditLogEntries` DROP COLUMN `OccurredAtUtcTicks`;");
                return;
            }

            migrationBuilder.DropColumn(
                name: "OccurredAtUtcTicks",
                table: "AuditLogEntries");
        }
    }
}
