using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IsshinAsshina.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReservationFareSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "FareAmount",
                table: "Reservations",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PaidAtUtc",
                table: "Reservations",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TravelClassName",
                table: "Reservations",
                type: "TEXT",
                nullable: false,
                defaultValue: "Non renseignée");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FareAmount",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "PaidAtUtc",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "TravelClassName",
                table: "Reservations");
        }
    }
}
