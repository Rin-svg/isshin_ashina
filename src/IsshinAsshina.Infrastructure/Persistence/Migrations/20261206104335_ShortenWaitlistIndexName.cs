using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IsshinAsshina.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ShortenWaitlistIndexName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameIndex(
                name: "IX_DepartureWaitlistEntries_DepartureId_CreatedAtUtc_PromotedAtUtc",
                table: "DepartureWaitlistEntries",
                newName: "IX_Waitlist_Departure_Created_Promoted");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameIndex(
                name: "IX_Waitlist_Departure_Created_Promoted",
                table: "DepartureWaitlistEntries",
                newName: "IX_DepartureWaitlistEntries_DepartureId_CreatedAtUtc_PromotedAtUtc");
        }
    }
}
