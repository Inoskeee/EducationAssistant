using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EducationAssistant.Infrastructure.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddEditableLabRubrics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_rubric_manually_edited",
                table: "laboratory_work_evaluation_profile",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "rubric_content_hash",
                table: "laboratory_work_evaluation_profile",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "rubric_updated_at_utc",
                table: "laboratory_work_evaluation_profile",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "rubric_updated_by_user_id",
                table: "laboratory_work_evaluation_profile",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "is_rubric_manually_edited",
                table: "laboratory_work_evaluation_profile");

            migrationBuilder.DropColumn(
                name: "rubric_content_hash",
                table: "laboratory_work_evaluation_profile");

            migrationBuilder.DropColumn(
                name: "rubric_updated_at_utc",
                table: "laboratory_work_evaluation_profile");

            migrationBuilder.DropColumn(
                name: "rubric_updated_by_user_id",
                table: "laboratory_work_evaluation_profile");
        }
    }
}
