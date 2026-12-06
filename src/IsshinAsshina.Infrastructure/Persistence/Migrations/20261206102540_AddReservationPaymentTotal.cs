using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IsshinAsshina.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReservationPaymentTotal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "TotalPaidAmount",
                table: "Reservations",
                type: "TEXT",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.Sql(
                "UPDATE Reservations SET TotalPaidAmount = FareAmount WHERE Status IN (1, 2)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TotalPaidAmount",
                table: "Reservations");
        }
    }
}
