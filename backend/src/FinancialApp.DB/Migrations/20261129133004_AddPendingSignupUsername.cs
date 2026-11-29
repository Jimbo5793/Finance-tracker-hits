using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinancialApp.DB.Migrations
{
    /// <inheritdoc />
    public partial class AddPendingSignupUsername : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Pending sign-ups live 10 minutes and have no username yet; those people simply sign up again.
            migrationBuilder.Sql("DELETE FROM pending_signups;");

            migrationBuilder.AddColumn<string>(
                name: "username",
                table: "pending_signups",
                type: "citext",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddCheckConstraint(
                name: "ck_pending_signups_username_format",
                table: "pending_signups",
                sql: "char_length(username) BETWEEN 3 AND 30 AND username !~ '[@[:space:]]'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_pending_signups_username_format",
                table: "pending_signups");

            migrationBuilder.DropColumn(
                name: "username",
                table: "pending_signups");
        }
    }
}
