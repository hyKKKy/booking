using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace booking.Migrations
{
    /// <inheritdoc />
    public partial class AddCheckedInRoomIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Bookings_RoomId_CheckedIn",
                table: "Bookings",
                column: "RoomId",
                unique: true,
                filter: "\"Status\" = 'CheckedIn'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Bookings_RoomId_CheckedIn",
                table: "Bookings");
        }
    }
}
