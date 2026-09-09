using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace EducationAssistant.Infrastructure.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddLabsEditing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "default_max_attempts",
                table: "laboratory_work",
                type: "integer",
                nullable: false,
                defaultValue: 3);

            migrationBuilder.CreateTable(
                name: "lab_attempt_allowance",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    laboratory_work_id = table.Column<int>(type: "integer", nullable: false),
                    student_user_id = table.Column<int>(type: "integer", nullable: false),
                    extra_attempts = table.Column<int>(type: "integer", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: true),
                    created_by_user_id = table.Column<int>(type: "integer", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lab_attempt_allowance", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "laboratory_work_assignment_file",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    laboratory_work_id = table.Column<int>(type: "integer", nullable: false),
                    file_name = table.Column<string>(type: "text", nullable: false),
                    content_type = table.Column<string>(type: "text", nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    content = table.Column<byte[]>(type: "bytea", nullable: false),
                    uploaded_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_laboratory_work_assignment_file", x => x.id);
                    table.ForeignKey(
                        name: "FK_laboratory_work_assignment_file_laboratory_work_laboratory_~",
                        column: x => x.laboratory_work_id,
                        principalTable: "laboratory_work",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "laboratory_work_stream_assignment",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    laboratory_work_id = table.Column<int>(type: "integer", nullable: false),
                    stream_id = table.Column<int>(type: "integer", nullable: false),
                    assigned_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_laboratory_work_stream_assignment", x => x.id);
                    table.ForeignKey(
                        name: "FK_laboratory_work_stream_assignment_laboratory_work_laborator~",
                        column: x => x.laboratory_work_id,
                        principalTable: "laboratory_work",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_laboratory_work_stream_assignment_streams_stream_id",
                        column: x => x.stream_id,
                        principalTable: "streams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_lab_attempt_allowance_laboratory_work_id_student_user_id",
                table: "lab_attempt_allowance",
                columns: new[] { "laboratory_work_id", "student_user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_laboratory_work_assignment_file_laboratory_work_id",
                table: "laboratory_work_assignment_file",
                column: "laboratory_work_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_laboratory_work_stream_assignment_laboratory_work_id_stream~",
                table: "laboratory_work_stream_assignment",
                columns: new[] { "laboratory_work_id", "stream_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_laboratory_work_stream_assignment_stream_id",
                table: "laboratory_work_stream_assignment",
                column: "stream_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "lab_attempt_allowance");

            migrationBuilder.DropTable(
                name: "laboratory_work_assignment_file");

            migrationBuilder.DropTable(
                name: "laboratory_work_stream_assignment");

            migrationBuilder.DropColumn(
                name: "default_max_attempts",
                table: "laboratory_work");
        }
    }
}
