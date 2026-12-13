using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace booking.Migrations
{
    /// <inheritdoc />
    public partial class AddInvitationsAndHotelCreator : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CreatedByUserId",
                table: "Hotels",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "HotelInvitations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HotelId = table.Column<Guid>(type: "uuid", nullable: false),
                    Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    InvitedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HotelInvitations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HotelInvitations_Hotels_HotelId",
                        column: x => x.HotelId,
                        principalTable: "Hotels",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_HotelInvitations_Users_InvitedByUserId",
                        column: x => x.InvitedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Hotels_CreatedByUserId",
                table: "Hotels",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_HotelInvitations_HotelId_Email",
                table: "HotelInvitations",
                columns: new[] { "HotelId", "Email" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HotelInvitations_InvitedByUserId",
                table: "HotelInvitations",
                column: "InvitedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_HotelInvitations_TokenHash",
                table: "HotelInvitations",
                column: "TokenHash",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Hotels_Users_CreatedByUserId",
                table: "Hotels",
                column: "CreatedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // Existing hotels count against one of their owners, so the limit on hotels waiting for
            // review does not start again from zero.
            migrationBuilder.Sql(
                """
                UPDATE "Hotels" AS h SET "CreatedByUserId" = (
                    SELECT m."UserId" FROM "HotelMembers" AS m
                    WHERE m."HotelId" = h."Id" AND m."Role" = 'Owner'
                    ORDER BY m."UserId" LIMIT 1);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Hotels_Users_CreatedByUserId",
                table: "Hotels");

            migrationBuilder.DropTable(
                name: "HotelInvitations");

            migrationBuilder.DropIndex(
                name: "IX_Hotels_CreatedByUserId",
                table: "Hotels");

            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                table: "Hotels");
        }
    }
}
