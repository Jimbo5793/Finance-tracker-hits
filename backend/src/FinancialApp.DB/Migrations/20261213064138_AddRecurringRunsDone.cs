using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinancialApp.DB.Migrations
{
    /// <inheritdoc />
    public partial class AddRecurringRunsDone : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "runs_done",
                table: "recurring_operations",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddCheckConstraint(
                name: "ck_recurring_operations_runs_done",
                table: "recurring_operations",
                sql: "runs_done >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_recurring_operations_runs_done",
                table: "recurring_operations");

            migrationBuilder.DropColumn(
                name: "runs_done",
                table: "recurring_operations");
        }
    }
}
