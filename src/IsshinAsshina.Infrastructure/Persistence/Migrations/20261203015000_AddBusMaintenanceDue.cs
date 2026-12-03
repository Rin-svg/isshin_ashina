using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IsshinAsshina.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBusMaintenanceDue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "MaintenanceDueAtUtc",
                table: "Buses",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MaintenanceDueAtUtc",
                table: "Buses");
        }
    }
}
