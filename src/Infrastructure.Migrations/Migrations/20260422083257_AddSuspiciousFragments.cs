using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace EducationAssistant.Infrastructure.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddSuspiciousFragments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "lab_submission_suspicious_fragment",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    lab_submission_id = table.Column<int>(type: "integer", nullable: false),
                    fragment_type = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    confidence = table.Column<decimal>(type: "numeric(4,3)", precision: 4, scale: 3, nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false),
                    excerpt = table.Column<string>(type: "text", nullable: false),
                    file_path = table.Column<string>(type: "text", nullable: true),
                    line_start = table.Column<int>(type: "integer", nullable: true),
                    line_end = table.Column<int>(type: "integer", nullable: true),
                    section = table.Column<string>(type: "text", nullable: true),
                    page = table.Column<int>(type: "integer", nullable: true),
                    detector_model = table.Column<string>(type: "text", nullable: true),
                    detector_schema_version = table.Column<string>(type: "text", nullable: true),
                    detected_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lab_submission_suspicious_fragment", x => x.id);
                    table.ForeignKey(
                        name: "FK_lab_submission_suspicious_fragment_lab_submission_lab_submi~",
                        column: x => x.lab_submission_id,
                        principalTable: "lab_submission",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_lab_submission_suspicious_fragment_lab_submission_id",
                table: "lab_submission_suspicious_fragment",
                column: "lab_submission_id");

            migrationBuilder.CreateIndex(
                name: "IX_lab_submission_suspicious_fragment_lab_submission_id_confid~",
                table: "lab_submission_suspicious_fragment",
                columns: new[] { "lab_submission_id", "confidence" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "lab_submission_suspicious_fragment");
        }
    }
}
