using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IsshinAsshina.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReservationRefundTransactions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ReservationRefundTransactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ReservationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", precision: 12, scale: 2, nullable: false),
                    ProcessedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReservationRefundTransactions", x => x.Id);
                    table.CheckConstraint("CK_ReservationRefundTransaction_Amount", "\"Amount\" > 0");
                    table.ForeignKey(
                        name: "FK_ReservationRefundTransactions_Reservations_ReservationId",
                        column: x => x.ReservationId,
                        principalTable: "Reservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReservationRefundTransactions_ReservationId_ProcessedAtUtc",
                table: "ReservationRefundTransactions",
                columns: new[] { "ReservationId", "ProcessedAtUtc" });

            migrationBuilder.Sql(
                """
                INSERT OR IGNORE INTO "ReservationRefundTransactions"
                    ("Id", "ReservationId", "Amount", "ProcessedAtUtc")
                SELECT "ReservationId", "ReservationId", "Amount", "ProcessedAtUtc"
                FROM "ReservationRefunds";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReservationRefundTransactions");
        }
    }
}
