using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinancialApp.DB.Migrations
{
    /// <inheritdoc />
    public partial class CreatePasswordResetCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "password_reset_codes_id_seq",
                startValue: 21000001L,
                maxValue: 21999999L);

            migrationBuilder.CreateTable(
                name: "password_reset_codes",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "nextval('password_reset_codes_id_seq')"),
                    email = table.Column<string>(type: "citext", nullable: false),
                    code_hash = table.Column<string>(type: "text", nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    used_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    failed_attempts = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_password_reset_codes", x => x.id);
                    table.CheckConstraint("ck_password_reset_codes_email_format", "email LIKE '%@%' AND char_length(email) <= 255");
                    table.CheckConstraint("ck_password_reset_codes_failed_attempts", "failed_attempts BETWEEN 0 AND 5");
                    table.CheckConstraint("ck_password_reset_codes_id_range", "id BETWEEN 21000001 AND 21999999");
                });

            migrationBuilder.CreateIndex(
                name: "ux_password_reset_codes_email",
                table: "password_reset_codes",
                column: "email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "password_reset_codes");

            migrationBuilder.DropSequence(
                name: "password_reset_codes_id_seq");
        }
    }
}
