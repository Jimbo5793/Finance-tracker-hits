using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinancialApp.DB.Migrations
{
    /// <inheritdoc />
    public partial class CreateRecurringRunIssues : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "recurring_run_issues_id_seq",
                startValue: 23000001L,
                maxValue: 23999999L);

            migrationBuilder.CreateTable(
                name: "recurring_run_issues",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "nextval('recurring_run_issues_id_seq')"),
                    recurring_operation_id = table.Column<int>(type: "integer", nullable: false),
                    run_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    error = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recurring_run_issues", x => x.id);
                    table.CheckConstraint("ck_recurring_run_issues_attempts", "attempts >= 0");
                    table.CheckConstraint("ck_recurring_run_issues_error_length", "char_length(error) <= 300");
                    table.CheckConstraint("ck_recurring_run_issues_id_range", "id BETWEEN 23000001 AND 23999999");
                    table.CheckConstraint("ck_recurring_run_issues_status", "status IN ('retrying', 'needs_check', 'resolved')");
                    table.ForeignKey(
                        name: "FK_recurring_run_issues_recurring_operations_recurring_operati~",
                        column: x => x.recurring_operation_id,
                        principalTable: "recurring_operations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_recurring_run_issues_status",
                table: "recurring_run_issues",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ux_recurring_run_issues_run",
                table: "recurring_run_issues",
                columns: new[] { "recurring_operation_id", "run_date" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "recurring_run_issues");

            migrationBuilder.DropSequence(
                name: "recurring_run_issues_id_seq");
        }
    }
}
