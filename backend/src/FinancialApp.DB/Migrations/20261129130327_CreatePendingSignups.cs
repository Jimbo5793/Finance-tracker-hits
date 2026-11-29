using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinancialApp.DB.Migrations
{
    /// <inheritdoc />
    public partial class CreatePendingSignups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "pending_signups_id_seq",
                startValue: 18000001L,
                maxValue: 18999999L);

            migrationBuilder.CreateTable(
                name: "pending_signups",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "nextval('pending_signups_id_seq')"),
                    email = table.Column<string>(type: "citext", nullable: false),
                    password_hash = table.Column<string>(type: "text", nullable: false),
                    code_hash = table.Column<string>(type: "text", nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pending_signups", x => x.id);
                    table.CheckConstraint("ck_pending_signups_email_format", "email LIKE '%@%' AND char_length(email) <= 255");
                    table.CheckConstraint("ck_pending_signups_id_range", "id BETWEEN 18000001 AND 18999999");
                });

            migrationBuilder.CreateIndex(
                name: "ux_pending_signups_email",
                table: "pending_signups",
                column: "email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pending_signups");

            migrationBuilder.DropSequence(
                name: "pending_signups_id_seq");
        }
    }
}
