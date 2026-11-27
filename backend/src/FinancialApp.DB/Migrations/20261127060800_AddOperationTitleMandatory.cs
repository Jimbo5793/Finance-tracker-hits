using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinancialApp.DB.Migrations
{
    /// <inheritdoc />
    public partial class AddOperationTitleMandatory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_mandatory",
                table: "operations",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "title",
                table: "operations",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");
            
            migrationBuilder.Sql(
                "UPDATE operations o SET title = left(COALESCE((SELECT c.name::text FROM categories c WHERE c.id = o.category_id), " +
                "CASE WHEN o.type = 'expense' THEN 'Expense' ELSE 'Income' END), 100) WHERE o.title = '';");

            migrationBuilder.Sql(
                "UPDATE operations o SET is_mandatory = COALESCE((SELECT s.is_mandatory FROM subcategories s WHERE s.id = o.subcategory_id), false) " +
                "WHERE o.type = 'expense';");

            migrationBuilder.AddCheckConstraint(
                name: "ck_operations_mandatory",
                table: "operations",
                sql: "(type = 'expense' AND is_mandatory IS NOT NULL) OR (type <> 'expense' AND is_mandatory IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_operations_title_length",
                table: "operations",
                sql: "char_length(title) BETWEEN 1 AND 100");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_operations_mandatory",
                table: "operations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_operations_title_length",
                table: "operations");

            migrationBuilder.DropColumn(
                name: "is_mandatory",
                table: "operations");

            migrationBuilder.DropColumn(
                name: "title",
                table: "operations");
        }
    }
}
