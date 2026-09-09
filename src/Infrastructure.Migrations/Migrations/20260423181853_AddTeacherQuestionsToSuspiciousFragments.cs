using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EducationAssistant.Infrastructure.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddTeacherQuestionsToSuspiciousFragments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "function_name",
                table: "lab_submission_suspicious_fragment",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "teacher_questions_json",
                table: "lab_submission_suspicious_fragment",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "function_name",
                table: "lab_submission_suspicious_fragment");

            migrationBuilder.DropColumn(
                name: "teacher_questions_json",
                table: "lab_submission_suspicious_fragment");
        }
    }
}
