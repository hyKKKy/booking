using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace booking.Migrations
{
    /// <inheritdoc />
    public partial class AddInventoryDays : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InventoryDays",
                columns: table => new
                {
                    RoomTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Total = table.Column<int>(type: "integer", nullable: false),
                    Booked = table.Column<int>(type: "integer", nullable: false),
                    Held = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryDays", x => new { x.RoomTypeId, x.Date });
                    table.CheckConstraint("CK_InventoryDays_NotOversold", "\"Booked\" >= 0 AND \"Held\" >= 0 AND \"Booked\" + \"Held\" <= \"Total\"");
                    table.ForeignKey(
                        name: "FK_InventoryDays_RoomTypes_RoomTypeId",
                        column: x => x.RoomTypeId,
                        principalTable: "RoomTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Count the bookings made before this migration into the new counters.
            // Only tonight and later: nothing can be booked in the past.
            migrationBuilder.Sql("""
                INSERT INTO "InventoryDays" ("RoomTypeId", "Date", "Total", "Booked", "Held")
                SELECT b."RoomTypeId", night::date,
                       (SELECT count(*) FROM "Rooms" r WHERE r."RoomTypeId" = b."RoomTypeId"),
                       count(*) FILTER (WHERE b."Status" IN ('Confirmed', 'CheckedIn')),
                       count(*) FILTER (WHERE b."Status" = 'Pending')
                FROM "Bookings" b
                CROSS JOIN LATERAL generate_series(
                    b."CheckIn"::timestamp, b."CheckOut"::timestamp - interval '1 day', interval '1 day') AS night
                WHERE b."Status" IN ('Pending', 'Confirmed', 'CheckedIn')
                  AND night::date >= (now() AT TIME ZONE 'UTC')::date
                GROUP BY b."RoomTypeId", night::date;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InventoryDays");
        }
    }
}
