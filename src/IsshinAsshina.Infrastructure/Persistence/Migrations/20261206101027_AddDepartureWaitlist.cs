using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IsshinAsshina.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDepartureWaitlist : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DepartureWaitlistEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    DepartureId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PassengerName = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    TravelClassName = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    FareAmount = table.Column<decimal>(type: "TEXT", precision: 12, scale: 2, nullable: false),
                    TicketCategory = table.Column<int>(type: "INTEGER", nullable: false),
                    IncludedBaggageKg = table.Column<int>(type: "INTEGER", nullable: false),
                    PromotedReservationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    PromotedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DepartureWaitlistEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DepartureWaitlistEntries_Departures_DepartureId",
                        column: x => x.DepartureId,
                        principalTable: "Departures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DepartureWaitlistEntries_DepartureId_CreatedAtUtc_PromotedAtUtc",
                table: "DepartureWaitlistEntries",
                columns: new[] { "DepartureId", "CreatedAtUtc", "PromotedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DepartureWaitlistEntries");
        }
    }
}
