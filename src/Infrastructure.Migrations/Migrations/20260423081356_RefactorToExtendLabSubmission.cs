using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace EducationAssistant.Infrastructure.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class RefactorToExtendLabSubmission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "lab_component_submission_file");

            migrationBuilder.DropTable(
                name: "lab_component_submission_result");

            migrationBuilder.DropTable(
                name: "lab_component_submission");

            migrationBuilder.DropIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_attempt_n~",
                table: "lab_submission");

            migrationBuilder.AddColumn<string>(
                name: "component",
                table: "lab_submission",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_attempt_n~",
                table: "lab_submission",
                columns: new[] { "student_user_id", "laboratory_work_id", "attempt_number" },
                unique: true,
                filter: "component IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_componen~1",
                table: "lab_submission",
                columns: new[] { "student_user_id", "laboratory_work_id", "component", "created_at_utc" },
                filter: "component IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_component~",
                table: "lab_submission",
                columns: new[] { "student_user_id", "laboratory_work_id", "component", "attempt_number" },
                unique: true,
                filter: "component IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_attempt_n~",
                table: "lab_submission");

            migrationBuilder.DropIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_componen~1",
                table: "lab_submission");

            migrationBuilder.DropIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_component~",
                table: "lab_submission");

            migrationBuilder.DropColumn(
                name: "component",
                table: "lab_submission");

            migrationBuilder.CreateTable(
                name: "lab_component_submission",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    laboratory_work_id = table.Column<int>(type: "integer", nullable: false),
                    attempt_number = table.Column<int>(type: "integer", nullable: false),
                    completed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    component = table.Column<string>(type: "text", nullable: false),
                    content_type = table.Column<string>(type: "text", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    error_message = table.Column<string>(type: "text", nullable: true),
                    file_size_bytes = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    original_file_name = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    student_user_id = table.Column<int>(type: "integer", nullable: false)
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
                    content = table.Column<byte[]>(type: "bytea", nullable: false),
                    lab_component_submission_id = table.Column<int>(type: "integer", nullable: false)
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
                    analyzed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    document_title = table.Column<string>(type: "text", nullable: true),
                    issues_high = table.Column<int>(type: "integer", nullable: true),
                    issues_low = table.Column<int>(type: "integer", nullable: true),
                    issues_medium = table.Column<int>(type: "integer", nullable: true),
                    issues_total = table.Column<int>(type: "integer", nullable: true),
                    language = table.Column<string>(type: "text", nullable: false),
                    recommendations_total = table.Column<int>(type: "integer", nullable: true),
                    result_json = table.Column<string>(type: "jsonb", nullable: false),
                    schema_version = table.Column<string>(type: "text", nullable: false),
                    scores_architecture = table.Column<int>(type: "integer", nullable: true),
                    scores_code = table.Column<int>(type: "integer", nullable: true),
                    scores_correctness = table.Column<int>(type: "integer", nullable: true),
                    scores_overall = table.Column<int>(type: "integer", nullable: true),
                    scores_readability = table.Column<int>(type: "integer", nullable: true),
                    scores_report = table.Column<int>(type: "integer", nullable: true),
                    scores_testing = table.Column<int>(type: "integer", nullable: true)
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
                name: "IX_lab_submission_student_user_id_laboratory_work_id_attempt_n~",
                table: "lab_submission",
                columns: new[] { "student_user_id", "laboratory_work_id", "attempt_number" },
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
        }
    }
}
