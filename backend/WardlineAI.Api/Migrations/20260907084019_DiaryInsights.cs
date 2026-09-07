using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    // Adds diary_insights: what the AI service last noticed in someone's diary.
    //
    // Purely additive — one new table, nothing existing altered — so it applies
    // to a live database without touching a diary entry, and Down drops it
    // without losing anything that cannot be recomputed. That is the point of
    // the shape: insights are a derived, current reading, and the next sweep
    // rebuilds every row here from journal_entries, which is the real record.
    //
    // One row per user, hence the unique index on user_id: a reading is replaced
    // rather than appended, because a statement about someone's last three weeks
    // stops being true as those weeks pass. generated_at is what makes a
    // superseded reading recognisable, and is indexed because finding stale ones
    // is exactly what the nightly sweep does.
    public partial class DiaryInsights : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "diary_insights",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    entry_count = table.Column<int>(type: "integer", nullable: false),
                    minimum_entries = table.Column<int>(type: "integer", nullable: false),
                    insights = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{\"insights\":[]}'::jsonb"),
                    generated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_diary_insights", x => x.id);
                    table.CheckConstraint("ck_diary_insights_status", "status IN ('ok', 'not_enough_data')");
                    table.ForeignKey(
                        name: "fk_diary_insights_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_diary_insights_generated_at",
                table: "diary_insights",
                column: "generated_at");

            migrationBuilder.CreateIndex(
                name: "ix_diary_insights_user_id",
                table: "diary_insights",
                column: "user_id",
                unique: true);
        }

        // Safe to run: nothing here is a source of truth. The diary itself is
        // untouched, and re-applying the migration lets the next sweep rebuild
        // every reading from it.
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "diary_insights");
        }
    }
}
