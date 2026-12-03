using IsshinAsshina.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IsshinAsshina.Infrastructure.Persistence.Migrations;

[DbContext(typeof(IsshinDbContext))]
[Migration("20261205000000_AddGpsAndTicketOptions")]
public sealed class AddGpsAndTicketOptions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Category",
            table: "TravelClasses",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);
        migrationBuilder.AddColumn<int>(
            name: "IncludedBaggageKg",
            table: "TravelClasses",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);
        migrationBuilder.AddColumn<int>(
            name: "TicketCategory",
            table: "Reservations",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);
        migrationBuilder.AddColumn<int>(
            name: "IncludedBaggageKg",
            table: "Reservations",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);
        migrationBuilder.AddColumn<double>(
            name: "OriginLatitude",
            table: "Routes",
            type: "REAL",
            nullable: true);
        migrationBuilder.AddColumn<double>(
            name: "OriginLongitude",
            table: "Routes",
            type: "REAL",
            nullable: true);
        migrationBuilder.AddColumn<double>(
            name: "DestinationLatitude",
            table: "Routes",
            type: "REAL",
            nullable: true);
        migrationBuilder.AddColumn<double>(
            name: "DestinationLongitude",
            table: "Routes",
            type: "REAL",
            nullable: true);

        migrationBuilder.Sql(
            "UPDATE \"TravelClasses\" SET \"Category\" = 1, \"IncludedBaggageKg\" = 30 "
            + "WHERE \"Name\" = 'VIP' COLLATE NOCASE");
        migrationBuilder.Sql(
            "UPDATE \"TravelClasses\" SET \"IncludedBaggageKg\" = 20 "
            + "WHERE \"Name\" = 'Confort' COLLATE NOCASE");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "Category", table: "TravelClasses");
        migrationBuilder.DropColumn(name: "IncludedBaggageKg", table: "TravelClasses");
        migrationBuilder.DropColumn(name: "TicketCategory", table: "Reservations");
        migrationBuilder.DropColumn(name: "IncludedBaggageKg", table: "Reservations");
        migrationBuilder.DropColumn(name: "OriginLatitude", table: "Routes");
        migrationBuilder.DropColumn(name: "OriginLongitude", table: "Routes");
        migrationBuilder.DropColumn(name: "DestinationLatitude", table: "Routes");
        migrationBuilder.DropColumn(name: "DestinationLongitude", table: "Routes");
    }
}
