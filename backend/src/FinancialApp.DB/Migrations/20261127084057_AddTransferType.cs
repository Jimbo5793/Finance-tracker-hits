using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinancialApp.DB.Migrations
{
    /// <inheritdoc />
    public partial class AddTransferType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_operations_type",
                table: "operations");

            migrationBuilder.AddColumn<int>(
                name: "to_wallet_id",
                table: "operations",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_operations_to_wallet",
                table: "operations",
                column: "to_wallet_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_operations_transfer_no_category",
                table: "operations",
                sql: "type <> 'transfer' OR (category_id IS NULL AND subcategory_id IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_operations_transfer_wallets",
                table: "operations",
                sql: "(type = 'transfer' AND to_wallet_id IS NOT NULL AND to_wallet_id <> wallet_id) OR (type <> 'transfer' AND to_wallet_id IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_operations_type",
                table: "operations",
                sql: "type IN ('income', 'expense', 'transfer')");

            migrationBuilder.AddForeignKey(
                name: "FK_operations_wallets_to_wallet_id",
                table: "operations",
                column: "to_wallet_id",
                principalTable: "wallets",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_operations_wallets_to_wallet_id",
                table: "operations");

            migrationBuilder.DropIndex(
                name: "ix_operations_to_wallet",
                table: "operations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_operations_transfer_no_category",
                table: "operations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_operations_transfer_wallets",
                table: "operations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_operations_type",
                table: "operations");

            migrationBuilder.DropColumn(
                name: "to_wallet_id",
                table: "operations");

            migrationBuilder.AddCheckConstraint(
                name: "ck_operations_type",
                table: "operations",
                sql: "type IN ('income', 'expense')");
        }
    }
}
