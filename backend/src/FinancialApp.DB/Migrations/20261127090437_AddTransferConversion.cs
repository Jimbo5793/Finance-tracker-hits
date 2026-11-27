using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinancialApp.DB.Migrations
{
    /// <inheritdoc />
    public partial class AddTransferConversion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "exchange_rate",
                table: "operations",
                type: "numeric(18,8)",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "rate_date",
                table: "operations",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "to_amount",
                table: "operations",
                type: "numeric(18,2)",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_operations_conversion_rate",
                table: "operations",
                sql: "exchange_rate IS NULL OR exchange_rate > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_operations_conversion_together",
                table: "operations",
                sql: "(to_amount IS NULL AND exchange_rate IS NULL AND rate_date IS NULL) OR (type = 'transfer' AND to_amount IS NOT NULL AND exchange_rate IS NOT NULL AND rate_date IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_operations_to_amount",
                table: "operations",
                sql: "to_amount IS NULL OR to_amount > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_operations_conversion_rate",
                table: "operations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_operations_conversion_together",
                table: "operations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_operations_to_amount",
                table: "operations");

            migrationBuilder.DropColumn(
                name: "exchange_rate",
                table: "operations");

            migrationBuilder.DropColumn(
                name: "rate_date",
                table: "operations");

            migrationBuilder.DropColumn(
                name: "to_amount",
                table: "operations");
        }
    }
}
