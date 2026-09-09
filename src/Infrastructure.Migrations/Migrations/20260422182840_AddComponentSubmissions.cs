using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace EducationAssistant.Infrastructure.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddComponentSubmissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "lab_component_config",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    laboratory_work_id = table.Column<int>(type: "integer", nullable: false),
                    code_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    report_enabled = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lab_component_config", x => x.id);
                    table.ForeignKey(
                        name: "FK_lab_component_config_laboratory_work_laboratory_work_id",
                        column: x => x.laboratory_work_id,
                        principalTable: "laboratory_work",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "lab_component_submission",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    laboratory_work_id = table.Column<int>(type: "integer", nullable: false),
                    student_user_id = table.Column<int>(type: "integer", nullable: false),
                    component = table.Column<string>(type: "text", nullable: false),
                    attempt_number = table.Column<int>(type: "integer", nullable: false),
                    original_file_name = table.Column<string>(type: "text", nullable: false),
                    content_type = table.Column<string>(type: "text", nullable: true),
                    file_size_bytes = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    status = table.Column<string>(type: "text", nullable: false),
                    error_message = table.Column<string>(type: "text", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    completed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lab_component_submission", x => x.id);
                    table.ForeignKey(
                        name: "FK_lab_component_submission_laboratory_work_laboratory_work_id",
                        column: x => x.laboratory_work_id,
                        principalTable: "laboratory_work",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "lab_component_submission_file",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    lab_component_submission_id = table.Column<int>(type: "integer", nullable: false),
                    content = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lab_component_submission_file", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "lab_component_submission_result",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    lab_component_submission_id = table.Column<int>(type: "integer", nullable: false),
                    schema_version = table.Column<string>(type: "text", nullable: false),
                    language = table.Column<string>(type: "text", nullable: false),
                    document_title = table.Column<string>(type: "text", nullable: true),
                    analyzed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    result_json = table.Column<string>(type: "jsonb", nullable: false),
                    scores_overall = table.Column<int>(type: "integer", nullable: true),
                    scores_report = table.Column<int>(type: "integer", nullable: true),
                    scores_code = table.Column<int>(type: "integer", nullable: true),
                    scores_readability = table.Column<int>(type: "integer", nullable: true),
                    scores_correctness = table.Column<int>(type: "integer", nullable: true),
                    scores_architecture = table.Column<int>(type: "integer", nullable: true),
                    scores_testing = table.Column<int>(type: "integer", nullable: true),
                    issues_total = table.Column<int>(type: "integer", nullable: true),
                    issues_high = table.Column<int>(type: "integer", nullable: true),
                    issues_medium = table.Column<int>(type: "integer", nullable: true),
                    issues_low = table.Column<int>(type: "integer", nullable: true),
                    recommendations_total = table.Column<int>(type: "integer", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lab_component_submission_result", x => x.id);
                    table.ForeignKey(
                        name: "FK_lab_component_submission_result_lab_component_submission_la~",
                        column: x => x.lab_component_submission_id,
                        principalTable: "lab_component_submission",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_lab_component_config_laboratory_work_id",
                table: "lab_component_config",
                column: "laboratory_work_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_lab_component_submission_laboratory_work_id",
                table: "lab_component_submission",
                column: "laboratory_work_id");

            migrationBuilder.CreateIndex(
                name: "IX_lab_component_submission_student_user_id_laboratory_work_i~1",
                table: "lab_component_submission",
                columns: new[] { "student_user_id", "laboratory_work_id", "component", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_lab_component_submission_student_user_id_laboratory_work_id~",
                table: "lab_component_submission",
                columns: new[] { "student_user_id", "laboratory_work_id", "component", "attempt_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_lab_component_submission_file_lab_component_submission_id",
                table: "lab_component_submission_file",
                column: "lab_component_submission_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_lab_component_submission_result_lab_component_submission_id",
                table: "lab_component_submission_result",
                column: "lab_component_submission_id",
                unique: true);

            // Backfill: existing labs get default config (code=true, report=true)
            migrationBuilder.Sql("""
                INSERT INTO lab_component_config (laboratory_work_id, code_enabled, report_enabled)
                SELECT id, TRUE, TRUE FROM laboratory_work
                WHERE NOT EXISTS (
                    SELECT 1 FROM lab_component_config WHERE laboratory_work_id = laboratory_work.id
                );
            """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "lab_component_config");

            migrationBuilder.DropTable(
                name: "lab_component_submission_file");

            migrationBuilder.DropTable(
                name: "lab_component_submission_result");

            migrationBuilder.DropTable(
                name: "lab_component_submission");
        }
    }
}
