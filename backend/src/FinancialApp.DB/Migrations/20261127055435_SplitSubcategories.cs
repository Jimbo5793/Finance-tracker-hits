using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinancialApp.DB.Migrations
{
    /// <inheritdoc />
    public partial class SplitSubcategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_categories_mandatory",
                table: "categories");

            migrationBuilder.DropColumn(
                name: "is_mandatory",
                table: "categories");

            migrationBuilder.CreateSequence<int>(
                name: "subcategories_id_seq",
                startValue: 15000001L,
                maxValue: 15999999L);

            migrationBuilder.AddColumn<int>(
                name: "subcategory_id",
                table: "operations",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "subcategories",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "nextval('subcategories_id_seq')"),
                    parent_id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "citext", nullable: false),
                    is_mandatory = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_subcategories", x => x.id);
                    table.UniqueConstraint("ak_subcategories_id_parent", x => new { x.id, x.parent_id });
                    table.CheckConstraint("ck_subcategories_id_range", "id BETWEEN 15000001 AND 15999999");
                    table.CheckConstraint("ck_subcategories_name_length", "char_length(name) BETWEEN 1 AND 30");
                    table.ForeignKey(
                        name: "FK_subcategories_categories_parent_id",
                        column: x => x.parent_id,
                        principalTable: "categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_operations_subcategory",
                table: "operations",
                column: "subcategory_id");

            migrationBuilder.CreateIndex(
                name: "IX_operations_subcategory_id_category_id",
                table: "operations",
                columns: new[] { "subcategory_id", "category_id" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_operations_subcategory_has_category",
                table: "operations",
                sql: "subcategory_id IS NULL OR category_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_subcategories_parent_name",
                table: "subcategories",
                columns: new[] { "parent_id", "name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_operations_subcategories_subcategory_id_category_id",
                table: "operations",
                columns: new[] { "subcategory_id", "category_id" },
                principalTable: "subcategories",
                principalColumns: new[] { "id", "parent_id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_operations_subcategories_subcategory_id_category_id",
                table: "operations");

            migrationBuilder.DropTable(
                name: "subcategories");

            migrationBuilder.DropIndex(
                name: "ix_operations_subcategory",
                table: "operations");

            migrationBuilder.DropIndex(
                name: "IX_operations_subcategory_id_category_id",
                table: "operations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_operations_subcategory_has_category",
                table: "operations");

            migrationBuilder.DropColumn(
                name: "subcategory_id",
                table: "operations");

            migrationBuilder.DropSequence(
                name: "subcategories_id_seq");

            migrationBuilder.AddColumn<bool>(
                name: "is_mandatory",
                table: "categories",
                type: "boolean",
                nullable: true);
            
            migrationBuilder.Sql("UPDATE categories SET is_mandatory = false WHERE kind = 'expense';");

            migrationBuilder.AddCheckConstraint(
                name: "ck_categories_mandatory",
                table: "categories",
                sql: "(kind = 'expense' AND is_mandatory IS NOT NULL) OR (kind = 'income' AND is_mandatory IS NULL)");
        }
    }
}
