using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace booking.Migrations
{
    /// <inheritdoc />
    public partial class AddBookingHolds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "HoldExpiresAt",
                table: "Bookings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_HoldExpiresAt",
                table: "Bookings",
                column: "HoldExpiresAt",
                filter: "\"Status\" = 'Pending'");

            // Pending bookings made before this migration get a day to be confirmed.
            migrationBuilder.Sql(
                """UPDATE "Bookings" SET "HoldExpiresAt" = now() + interval '24 hours' WHERE "Status" = 'Pending';""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The previous version cannot read the Expired status.
            migrationBuilder.Sql("""UPDATE "Bookings" SET "Status" = 'Cancelled' WHERE "Status" = 'Expired';""");

            migrationBuilder.DropIndex(
                name: "IX_Bookings_HoldExpiresAt",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "HoldExpiresAt",
                table: "Bookings");
        }
    }
}
