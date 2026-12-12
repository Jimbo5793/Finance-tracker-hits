using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinancialApp.DB.Migrations
{
    /// <inheritdoc />
    public partial class AddCategorySortOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "sort_order",
                table: "categories",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Existing categories keep the order they were created in (ids come from a sequence), per user.
            migrationBuilder.Sql("""
                UPDATE categories AS c
                SET sort_order = o.position
                FROM (SELECT id, ROW_NUMBER() OVER (PARTITION BY user_id ORDER BY id) AS position FROM categories) AS o
                WHERE c.id = o.id;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "sort_order",
                table: "categories");
        }
    }
}
