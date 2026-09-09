using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EducationAssistant.Infrastructure.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddLabWorksAndSubmissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "laboratory_work",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    number = table.Column<int>(type: "integer", nullable: false),
                    title = table.Column<string>(type: "text", nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_laboratory_work", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "lab_submission",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    student_user_id = table.Column<int>(type: "integer", nullable: false),
                    laboratory_work_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_lab_submission", x => x.id);
                    table.ForeignKey(
                        name: "FK_lab_submission_laboratory_work_laboratory_work_id",
                        column: x => x.laboratory_work_id,
                        principalTable: "laboratory_work",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "lab_submission_result",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    lab_submission_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                    issues_total = table.Column<int>(type: "integer", nullable: true),
                    issues_high = table.Column<int>(type: "integer", nullable: true),
                    issues_medium = table.Column<int>(type: "integer", nullable: true),
                    issues_low = table.Column<int>(type: "integer", nullable: true),
                    recommendations_total = table.Column<int>(type: "integer", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lab_submission_result", x => x.id);
                    table.ForeignKey(
                        name: "FK_lab_submission_result_lab_submission_lab_submission_id",
                        column: x => x.lab_submission_id,
                        principalTable: "lab_submission",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_lab_submission_laboratory_work_id",
                table: "lab_submission",
                column: "laboratory_work_id");

            migrationBuilder.CreateIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_attempt_n~",
                table: "lab_submission",
                columns: new[] { "student_user_id", "laboratory_work_id", "attempt_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_created_a~",
                table: "lab_submission",
                columns: new[] { "student_user_id", "laboratory_work_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_lab_submission_result_lab_submission_id",
                table: "lab_submission_result",
                column: "lab_submission_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_laboratory_work_number",
                table: "laboratory_work",
                column: "number",
                unique: true);

            // Seed: 6 laboratory works
            migrationBuilder.InsertData(
                table: "laboratory_work",
                columns: new[] { "id", "number", "title", "description", "is_active", "created_at_utc" },
                values: new object[,]
                {
                    { new Guid("11111111-1111-1111-1111-111111111101"), 1, "Лабораторная работа №1", "Введение / базовые конструкции языка", true, DateTimeOffset.UtcNow },
                    { new Guid("11111111-1111-1111-1111-111111111102"), 2, "Лабораторная работа №2", "Условия, циклы и функции", true, DateTimeOffset.UtcNow },
                    { new Guid("11111111-1111-1111-1111-111111111103"), 3, "Лабораторная работа №3", "Массивы, списки и коллекции", true, DateTimeOffset.UtcNow },
                    { new Guid("11111111-1111-1111-1111-111111111104"), 4, "Лабораторная работа №4", "Объектно-ориентированное программирование", true, DateTimeOffset.UtcNow },
                    { new Guid("11111111-1111-1111-1111-111111111105"), 5, "Лабораторная работа №5", "Обработка исключений и файловый ввод/вывод", true, DateTimeOffset.UtcNow },
                    { new Guid("11111111-1111-1111-1111-111111111106"), 6, "Лабораторная работа №6", "Алгоритмы сортировки и поиска", true, DateTimeOffset.UtcNow },
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "laboratory_work",
                keyColumn: "id",
                keyValues: new object[]
                {
                    new Guid("11111111-1111-1111-1111-111111111101"),
                    new Guid("11111111-1111-1111-1111-111111111102"),
                    new Guid("11111111-1111-1111-1111-111111111103"),
                    new Guid("11111111-1111-1111-1111-111111111104"),
                    new Guid("11111111-1111-1111-1111-111111111105"),
                    new Guid("11111111-1111-1111-1111-111111111106"),
                });

            migrationBuilder.DropTable(
                name: "lab_submission_result");

            migrationBuilder.DropTable(
                name: "lab_submission");

            migrationBuilder.DropTable(
                name: "laboratory_work");
        }
    }
}
