using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinancialApp.DB.Migrations
{
    /// <inheritdoc />
    public partial class CreateRateJobRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "rate_job_runs_id_seq",
                startValue: 17000001L,
                maxValue: 17999999L);

            migrationBuilder.CreateTable(
                name: "rate_job_runs",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "nextval('rate_job_runs_id_seq')"),
                    started_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    finished_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    rate_date = table.Column<DateOnly>(type: "date", nullable: true),
                    error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_rate_job_runs", x => x.id);
                    table.CheckConstraint("ck_rate_job_runs_attempts", "attempts >= 1");
                    table.CheckConstraint("ck_rate_job_runs_id_range", "id BETWEEN 17000001 AND 17999999");
                    table.CheckConstraint("ck_rate_job_runs_result", "(status = 'succeeded' AND rate_date IS NOT NULL AND error IS NULL) OR (status = 'failed' AND rate_date IS NULL AND error IS NOT NULL)");
                    table.CheckConstraint("ck_rate_job_runs_status", "status IN ('succeeded', 'failed')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_rate_job_runs_started_at",
                table: "rate_job_runs",
                column: "started_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "rate_job_runs");

            migrationBuilder.DropSequence(
                name: "rate_job_runs_id_seq");
        }
    }
}
