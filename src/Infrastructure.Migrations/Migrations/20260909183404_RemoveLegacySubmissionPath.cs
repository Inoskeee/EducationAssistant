using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EducationAssistant.Infrastructure.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class RemoveLegacySubmissionPath : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Legacy whole-lab submissions (component IS NULL) are no longer supported; dependent rows cascade.
            migrationBuilder.Sql("DELETE FROM lab_submission WHERE component IS NULL;");

            migrationBuilder.DropIndex(
                name: "IX_lab_submission_laboratory_work_id",
                table: "lab_submission");

            migrationBuilder.DropIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_attempt_n~",
                table: "lab_submission");

            migrationBuilder.DropIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_componen~1",
                table: "lab_submission");

            migrationBuilder.DropIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_component~",
                table: "lab_submission");

            migrationBuilder.DropIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_created_a~",
                table: "lab_submission");

            migrationBuilder.DropColumn(
                name: "compiled_rubric_text",
                table: "laboratory_work_evaluation_profile");

            migrationBuilder.AlterColumn<string>(
                name: "component",
                table: "lab_submission",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_lab_submission_laboratory_work_id_component",
                table: "lab_submission",
                columns: new[] { "laboratory_work_id", "component" });

            migrationBuilder.CreateIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_componen~1",
                table: "lab_submission",
                columns: new[] { "student_user_id", "laboratory_work_id", "component", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_component~",
                table: "lab_submission",
                columns: new[] { "student_user_id", "laboratory_work_id", "component", "attempt_number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_lab_submission_laboratory_work_id_component",
                table: "lab_submission");

            migrationBuilder.DropIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_componen~1",
                table: "lab_submission");

            migrationBuilder.DropIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_component~",
                table: "lab_submission");

            migrationBuilder.AddColumn<string>(
                name: "compiled_rubric_text",
                table: "laboratory_work_evaluation_profile",
                type: "text",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "component",
                table: "lab_submission",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(16)",
                oldMaxLength: 16);

            migrationBuilder.CreateIndex(
                name: "IX_lab_submission_laboratory_work_id",
                table: "lab_submission",
                column: "laboratory_work_id");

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

            migrationBuilder.CreateIndex(
                name: "IX_lab_submission_student_user_id_laboratory_work_id_created_a~",
                table: "lab_submission",
                columns: new[] { "student_user_id", "laboratory_work_id", "created_at_utc" });
        }
    }
}
