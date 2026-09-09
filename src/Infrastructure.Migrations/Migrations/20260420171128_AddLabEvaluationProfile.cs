using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace EducationAssistant.Infrastructure.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddLabEvaluationProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "content_hash",
                table: "laboratory_work_assignment_file",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "laboratory_work_evaluation_profile",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    laboratory_work_id = table.Column<int>(type: "integer", nullable: false),
                    teacher_prompt = table.Column<string>(type: "text", nullable: true),
                    compiled_rubric_json = table.Column<string>(type: "jsonb", nullable: true),
                    compiled_rubric_text = table.Column<string>(type: "text", nullable: true),
                    rubric_version = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    source_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    compiled_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    compile_status = table.Column<string>(type: "text", nullable: false),
                    compile_error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_laboratory_work_evaluation_profile", x => x.id);
                    table.ForeignKey(
                        name: "FK_laboratory_work_evaluation_profile_laboratory_work_laborato~",
                        column: x => x.laboratory_work_id,
                        principalTable: "laboratory_work",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_laboratory_work_evaluation_profile_laboratory_work_id",
                table: "laboratory_work_evaluation_profile",
                column: "laboratory_work_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "laboratory_work_evaluation_profile");

            migrationBuilder.DropColumn(
                name: "content_hash",
                table: "laboratory_work_assignment_file");
        }
    }
}
