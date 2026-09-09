using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace EducationAssistant.Infrastructure.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddStreamsAndGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ── 1. Create streams table ───────────────────────────────────────
            migrationBuilder.CreateTable(
                name: "streams",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_streams", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_streams_code",
                table: "streams",
                column: "code",
                unique: true);

            // ── 2. Create student_groups table ────────────────────────────────
            migrationBuilder.CreateTable(
                name: "student_groups",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    stream_id = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_student_groups", x => x.id);
                    table.ForeignKey(
                        name: "FK_student_groups_streams_stream_id",
                        column: x => x.stream_id,
                        principalTable: "streams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_student_groups_stream_id_code",
                table: "student_groups",
                columns: new[] { "stream_id", "code" },
                unique: true);

            // ── 3. Add nullable FK columns to users ───────────────────────────
            migrationBuilder.AddColumn<int>(
                name: "stream_id",
                table: "users",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "student_group_id",
                table: "users",
                type: "integer",
                nullable: true);

            // ── 4. Backfill: seed UNASSIGNED stream and group, assign students ─
            migrationBuilder.Sql(@"
                INSERT INTO streams (code, is_active, created_at_utc)
                VALUES ('UNASSIGNED', true, NOW());

                INSERT INTO student_groups (code, stream_id, is_active, created_at_utc)
                VALUES ('UNASSIGNED-1', (SELECT id FROM streams WHERE code = 'UNASSIGNED'), true, NOW());

                UPDATE users
                SET stream_id        = (SELECT id FROM streams        WHERE code = 'UNASSIGNED'),
                    student_group_id = (SELECT id FROM student_groups WHERE code = 'UNASSIGNED-1')
                WHERE role = 1;
            ");

            // ── 5. Add FK indexes on users ────────────────────────────────────
            migrationBuilder.CreateIndex(
                name: "IX_users_stream_id",
                table: "users",
                column: "stream_id");

            migrationBuilder.CreateIndex(
                name: "IX_users_student_group_id",
                table: "users",
                column: "student_group_id");

            migrationBuilder.AddForeignKey(
                name: "FK_users_streams_stream_id",
                table: "users",
                column: "stream_id",
                principalTable: "streams",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_users_student_groups_student_group_id",
                table: "users",
                column: "student_group_id",
                principalTable: "student_groups",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // ── 6. CHECK constraints (role stored as int: Student=1) ──────────
            migrationBuilder.Sql(@"
                ALTER TABLE users
                    ADD CONSTRAINT chk_users_student_has_stream_and_group
                    CHECK (role <> 1 OR (stream_id IS NOT NULL AND student_group_id IS NOT NULL));

                ALTER TABLE users
                    ADD CONSTRAINT chk_users_non_student_no_stream_or_group
                    CHECK (role = 1 OR (stream_id IS NULL AND student_group_id IS NULL));
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                ALTER TABLE users DROP CONSTRAINT IF EXISTS chk_users_student_has_stream_and_group;
                ALTER TABLE users DROP CONSTRAINT IF EXISTS chk_users_non_student_no_stream_or_group;
            ");

            migrationBuilder.DropForeignKey(name: "FK_users_streams_stream_id", table: "users");
            migrationBuilder.DropForeignKey(name: "FK_users_student_groups_student_group_id", table: "users");
            migrationBuilder.DropIndex(name: "IX_users_stream_id", table: "users");
            migrationBuilder.DropIndex(name: "IX_users_student_group_id", table: "users");

            migrationBuilder.DropColumn(name: "stream_id", table: "users");
            migrationBuilder.DropColumn(name: "student_group_id", table: "users");

            migrationBuilder.DropTable(name: "student_groups");
            migrationBuilder.DropTable(name: "streams");
        }
    }
}
