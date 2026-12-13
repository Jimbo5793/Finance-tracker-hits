using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinancialApp.DB.Migrations
{
    /// <inheritdoc />
    public partial class AddPlanCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "currency", table: "plans", type: "character varying(3)", maxLength: 3, nullable: true);

            migrationBuilder.Sql(
                "UPDATE plans SET currency = u.primary_currency FROM users u WHERE u.id = plans.user_id;");

            migrationBuilder.AlterColumn<string>(
                name: "currency", table: "plans", type: "character varying(3)", maxLength: 3, nullable: false,
                oldClrType: typeof(string), oldType: "character varying(3)", oldMaxLength: 3, oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "currency",
                table: "plans");
        }
    }
}
