using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EducationAssistant.Infrastructure.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class RemoveScoresAddCriteriaAndReviewStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "scores_architecture",
                table: "lab_submission_result");

            migrationBuilder.DropColumn(
                name: "scores_code",
                table: "lab_submission_result");

            migrationBuilder.DropColumn(
                name: "scores_correctness",
                table: "lab_submission_result");

            migrationBuilder.RenameColumn(
                name: "scores_testing",
                table: "lab_submission_result",
                newName: "criteria_unknown");

            migrationBuilder.RenameColumn(
                name: "scores_report",
                table: "lab_submission_result",
                newName: "criteria_partial");

            migrationBuilder.RenameColumn(
                name: "scores_readability",
                table: "lab_submission_result",
                newName: "criteria_missing");

            migrationBuilder.RenameColumn(
                name: "scores_overall",
                table: "lab_submission_result",
                newName: "criteria_met");

            migrationBuilder.AddColumn<string>(
                name: "review_status",
                table: "lab_submission_result",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "review_status",
                table: "lab_submission_result");

            migrationBuilder.RenameColumn(
                name: "criteria_unknown",
                table: "lab_submission_result",
                newName: "scores_testing");

            migrationBuilder.RenameColumn(
                name: "criteria_partial",
                table: "lab_submission_result",
                newName: "scores_report");

            migrationBuilder.RenameColumn(
                name: "criteria_missing",
                table: "lab_submission_result",
                newName: "scores_readability");

            migrationBuilder.RenameColumn(
                name: "criteria_met",
                table: "lab_submission_result",
                newName: "scores_overall");

            migrationBuilder.AddColumn<int>(
                name: "scores_architecture",
                table: "lab_submission_result",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "scores_code",
                table: "lab_submission_result",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "scores_correctness",
                table: "lab_submission_result",
                type: "integer",
                nullable: true);
        }
    }
}
