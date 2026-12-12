using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinancialApp.DB.Migrations
{
    /// <inheritdoc />
    public partial class AddUserPrimaryCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "primary_currency",
                table: "users",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_users_primary_currency",
                table: "users",
                column: "primary_currency");

            migrationBuilder.AddForeignKey(
                name: "FK_users_currencies_primary_currency",
                table: "users",
                column: "primary_currency",
                principalTable: "currencies",
                principalColumn: "code",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_users_currencies_primary_currency",
                table: "users");

            migrationBuilder.DropIndex(
                name: "IX_users_primary_currency",
                table: "users");

            migrationBuilder.DropColumn(
                name: "primary_currency",
                table: "users");
        }
    }
}
