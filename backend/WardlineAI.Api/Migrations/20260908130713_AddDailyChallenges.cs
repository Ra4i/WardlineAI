using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace WardlineAI.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddDailyChallenges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "challenge_templates",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    title = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    completion_event = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    required_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_challenge_templates", x => x.id);
                    table.CheckConstraint("ck_challenge_templates_completion_event", "completion_event IN ('diary_entry_logged', 'action_plan_task_completed')");
                });

            migrationBuilder.CreateTable(
                name: "daily_challenge_assignments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    challenge_template_id = table.Column<Guid>(type: "uuid", nullable: false),
                    assigned_date = table.Column<DateOnly>(type: "date", nullable: false),
                    progress = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    is_completed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_daily_challenge_assignments", x => x.id);
                    table.ForeignKey(
                        name: "fk_daily_challenge_assignments_challenge_templates_challenge_t",
                        column: x => x.challenge_template_id,
                        principalTable: "challenge_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_daily_challenge_assignments_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "challenge_templates",
                columns: new[] { "id", "code", "completion_event", "created_at", "description", "is_active", "required_count", "title", "updated_at" },
                values: new object[,]
                {
                    { new Guid("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c01"), "log_mood_today", "diary_entry_logged", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Направи един запис в дневника днес.", true, 1, "Отбележи настроението си днес", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c02"), "complete_one_task_today", "action_plan_task_completed", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Отметни поне една задача от плана си днес.", true, 1, "Направи една малка стъпка", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c03"), "complete_two_tasks_today", "action_plan_task_completed", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Отметни две задачи от плана си днес.", true, 2, "Завърши 2 стъпки от плана", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c04"), "reflect_in_diary", "diary_entry_logged", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Запиши какво ти помогна днес в дневника.", true, 1, "Отдели момент за размисъл", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c05"), "check_in_twice", "diary_entry_logged", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Направи два записа в дневника днес.", true, 2, "Провери се сутрин и вечер", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.CreateIndex(
                name: "ix_challenge_templates_code",
                table: "challenge_templates",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_daily_challenge_assignments_challenge_template_id",
                table: "daily_challenge_assignments",
                column: "challenge_template_id");

            migrationBuilder.CreateIndex(
                name: "ix_daily_challenge_assignments_user_id_assigned_date",
                table: "daily_challenge_assignments",
                columns: new[] { "user_id", "assigned_date" });

            migrationBuilder.CreateIndex(
                name: "ix_daily_challenge_assignments_user_id_assigned_date_challenge",
                table: "daily_challenge_assignments",
                columns: new[] { "user_id", "assigned_date", "challenge_template_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "daily_challenge_assignments");

            migrationBuilder.DropTable(
                name: "challenge_templates");
        }
    }
}
