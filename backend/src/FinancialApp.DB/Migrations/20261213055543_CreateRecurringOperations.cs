using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinancialApp.DB.Migrations
{
    /// <inheritdoc />
    public partial class CreateRecurringOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "recurring_operations_id_seq",
                startValue: 22000001L,
                maxValue: 22999999L);

            migrationBuilder.AddColumn<int>(
                name: "recurring_operation_id",
                table: "operations",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "scheduled_for",
                table: "operations",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "recurring_operations",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "nextval('recurring_operations_id_seq')"),
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    wallet_id = table.Column<int>(type: "integer", nullable: false),
                    type = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    title = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    category_id = table.Column<int>(type: "integer", nullable: true),
                    subcategory_id = table.Column<int>(type: "integer", nullable: true),
                    is_mandatory = table.Column<bool>(type: "boolean", nullable: true),
                    comment = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    day_of_month = table.Column<int>(type: "integer", nullable: false),
                    starts_on = table.Column<DateOnly>(type: "date", nullable: false),
                    ends_on = table.Column<DateOnly>(type: "date", nullable: true),
                    max_runs = table.Column<int>(type: "integer", nullable: true),
                    count_in_plan = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    last_run_on = table.Column<DateOnly>(type: "date", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recurring_operations", x => x.id);
                    table.CheckConstraint("ck_recurring_operations_amount", "amount > 0");
                    table.CheckConstraint("ck_recurring_operations_comment_length", "char_length(comment) <= 200");
                    table.CheckConstraint("ck_recurring_operations_day", "day_of_month BETWEEN 1 AND 31");
                    table.CheckConstraint("ck_recurring_operations_end_after_start", "ends_on IS NULL OR ends_on >= starts_on");
                    table.CheckConstraint("ck_recurring_operations_id_range", "id BETWEEN 22000001 AND 22999999");
                    table.CheckConstraint("ck_recurring_operations_mandatory", "(type = 'expense' AND is_mandatory IS NOT NULL) OR (type <> 'expense' AND is_mandatory IS NULL)");
                    table.CheckConstraint("ck_recurring_operations_max_runs", "max_runs IS NULL OR max_runs > 0");
                    table.CheckConstraint("ck_recurring_operations_one_end", "ends_on IS NULL OR max_runs IS NULL");
                    table.CheckConstraint("ck_recurring_operations_subcategory_has_category", "subcategory_id IS NULL OR category_id IS NOT NULL");
                    table.CheckConstraint("ck_recurring_operations_title_length", "char_length(title) BETWEEN 1 AND 100");
                    table.CheckConstraint("ck_recurring_operations_type", "type IN ('income', 'expense')");
                    table.ForeignKey(
                        name: "FK_recurring_operations_categories_category_id",
                        column: x => x.category_id,
                        principalTable: "categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_recurring_operations_subcategories_subcategory_id_category_~",
                        columns: x => new { x.subcategory_id, x.category_id },
                        principalTable: "subcategories",
                        principalColumns: new[] { "id", "parent_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_recurring_operations_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_recurring_operations_wallets_wallet_id",
                        column: x => x.wallet_id,
                        principalTable: "wallets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ux_operations_recurring_date",
                table: "operations",
                columns: new[] { "recurring_operation_id", "scheduled_for" },
                unique: true,
                filter: "recurring_operation_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_operations_recurring_has_date",
                table: "operations",
                sql: "recurring_operation_id IS NULL OR scheduled_for IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_recurring_operations_category_id",
                table: "recurring_operations",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "IX_recurring_operations_subcategory_id_category_id",
                table: "recurring_operations",
                columns: new[] { "subcategory_id", "category_id" });

            migrationBuilder.CreateIndex(
                name: "ix_recurring_operations_user_active",
                table: "recurring_operations",
                columns: new[] { "user_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "ix_recurring_operations_wallet",
                table: "recurring_operations",
                column: "wallet_id");

            migrationBuilder.AddForeignKey(
                name: "FK_operations_recurring_operations_recurring_operation_id",
                table: "operations",
                column: "recurring_operation_id",
                principalTable: "recurring_operations",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_operations_recurring_operations_recurring_operation_id",
                table: "operations");

            migrationBuilder.DropTable(
                name: "recurring_operations");

            migrationBuilder.DropIndex(
                name: "ux_operations_recurring_date",
                table: "operations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_operations_recurring_has_date",
                table: "operations");

            migrationBuilder.DropColumn(
                name: "recurring_operation_id",
                table: "operations");

            migrationBuilder.DropColumn(
                name: "scheduled_for",
                table: "operations");

            migrationBuilder.DropSequence(
                name: "recurring_operations_id_seq");
        }
    }
}
