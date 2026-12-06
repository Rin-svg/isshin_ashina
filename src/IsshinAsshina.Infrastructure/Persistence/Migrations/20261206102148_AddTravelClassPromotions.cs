using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IsshinAsshina.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTravelClassPromotions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PromotionDiscountPercent",
                table: "TravelClasses",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PromotionEndsAtUtc",
                table: "TravelClasses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PromotionStartsAtUtc",
                table: "TravelClasses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_TravelClass_PromotionDiscountPercent",
                table: "TravelClasses",
                sql: "\"PromotionDiscountPercent\" IS NULL OR \"PromotionDiscountPercent\" BETWEEN 1 AND 90");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TravelClass_PromotionDiscountPercent",
                table: "TravelClasses");

            migrationBuilder.DropColumn(
                name: "PromotionDiscountPercent",
                table: "TravelClasses");

            migrationBuilder.DropColumn(
                name: "PromotionEndsAtUtc",
                table: "TravelClasses");

            migrationBuilder.DropColumn(
                name: "PromotionStartsAtUtc",
                table: "TravelClasses");
        }
    }
}
