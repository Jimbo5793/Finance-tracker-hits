using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinancialApp.DB.Migrations
{
    /// <inheritdoc />
    public partial class CreatePlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "plan_items_id_seq",
                startValue: 20000001L,
                maxValue: 20999999L);

            migrationBuilder.CreateSequence<int>(
                name: "plans_id_seq",
                startValue: 19000001L,
                maxValue: 19999999L);

            migrationBuilder.CreateTable(
                name: "plans",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "nextval('plans_id_seq')"),
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    month = table.Column<DateOnly>(type: "date", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plans", x => x.id);
                    table.CheckConstraint("ck_plans_id_range", "id BETWEEN 19000001 AND 19999999");
                    table.CheckConstraint("ck_plans_month_first_day", "EXTRACT(DAY FROM month) = 1");
                    table.ForeignKey(
                        name: "FK_plans_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "plan_items",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "nextval('plan_items_id_seq')"),
                    plan_id = table.Column<int>(type: "integer", nullable: false),
                    category_id = table.Column<int>(type: "integer", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plan_items", x => x.id);
                    table.CheckConstraint("ck_plan_items_amount", "amount >= 0");
                    table.CheckConstraint("ck_plan_items_id_range", "id BETWEEN 20000001 AND 20999999");
                    table.ForeignKey(
                        name: "FK_plan_items_categories_category_id",
                        column: x => x.category_id,
                        principalTable: "categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_plan_items_plans_plan_id",
                        column: x => x.plan_id,
                        principalTable: "plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_plan_items_category",
                table: "plan_items",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "ux_plan_items_plan_category",
                table: "plan_items",
                columns: new[] { "plan_id", "category_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_plans_user_month",
                table: "plans",
                columns: new[] { "user_id", "month" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "plan_items");

            migrationBuilder.DropTable(
                name: "plans");

            migrationBuilder.DropSequence(
                name: "plan_items_id_seq");

            migrationBuilder.DropSequence(
                name: "plans_id_seq");
        }
    }
}
