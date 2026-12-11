using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace booking.Migrations
{
    /// <inheritdoc />
    public partial class AddUserColumnLimits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Emails are now stored in lower case. Convert existing rows before the CHECK constraint is
            // added. If two rows differ only by case, the unique index makes this fail on purpose:
            // such accounts need a manual decision.
            migrationBuilder.Sql("UPDATE \"Users\" SET \"Email\" = lower(\"Email\") WHERE \"Email\" <> lower(\"Email\");");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Users",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Users",
                type: "character varying(254)",
                maxLength: 254,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Users_Email_Lowercase",
                table: "Users",
                sql: "\"Email\" = lower(\"Email\")");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Users_Email_Lowercase",
                table: "Users");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Users",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Users",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(254)",
                oldMaxLength: 254);
        }
    }
}
