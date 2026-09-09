using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace EducationAssistant.Infrastructure.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddPipelineCachingAndSuspicionLevel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "confidence_level",
                table: "lab_submission_suspicious_fragment",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "signals_json",
                table: "lab_submission_suspicious_fragment",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "lab_analysis_final_cache",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    cache_key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    lab_id = table.Column<int>(type: "integer", nullable: false),
                    component = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    artifact_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    prompt_version = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    model = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    profile = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    result_json = table.Column<string>(type: "jsonb", nullable: false),
                    review_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    issues_total = table.Column<int>(type: "integer", nullable: false),
                    issues_high = table.Column<int>(type: "integer", nullable: false),
                    issues_medium = table.Column<int>(type: "integer", nullable: false),
                    issues_low = table.Column<int>(type: "integer", nullable: false),
                    recommendations_total = table.Column<int>(type: "integer", nullable: false),
                    criteria_met = table.Column<int>(type: "integer", nullable: false),
                    criteria_partial = table.Column<int>(type: "integer", nullable: false),
                    criteria_missing = table.Column<int>(type: "integer", nullable: false),
                    criteria_unknown = table.Column<int>(type: "integer", nullable: false),
                    document_title = table.Column<string>(type: "text", nullable: true),
                    analyzed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lab_analysis_final_cache", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "lab_analysis_stage_cache",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    cache_key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    stage_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    lab_id = table.Column<int>(type: "integer", nullable: false),
                    component = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    artifact_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    prompt_version = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    model = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    input_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    result_json = table.Column<string>(type: "jsonb", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lab_analysis_stage_cache", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_lab_analysis_final_cache_cache_key",
                table: "lab_analysis_final_cache",
                column: "cache_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_lab_analysis_stage_cache_cache_key",
                table: "lab_analysis_stage_cache",
                column: "cache_key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "lab_analysis_final_cache");

            migrationBuilder.DropTable(
                name: "lab_analysis_stage_cache");

            migrationBuilder.DropColumn(
                name: "confidence_level",
                table: "lab_submission_suspicious_fragment");

            migrationBuilder.DropColumn(
                name: "signals_json",
                table: "lab_submission_suspicious_fragment");
        }
    }
}
