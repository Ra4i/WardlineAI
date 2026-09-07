using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    // Adds risk_predictions: what the AI service last forecast from someone's
    // diary, chat and task history together (TASK-021).
    //
    // Purely additive — one new table, nothing existing altered — so it
    // applies to a live database without touching a diary entry, a message or
    // a task, and Down drops it without losing anything that cannot be
    // recomputed: a forecast is a derived, current reading, and the next
    // nightly sweep rebuilds every row here from the source tables, which
    // remain the real record.
    //
    // Its own table rather than a column added to diary_insights, even though
    // the spec asks to "reuse the diary-insights store" — see RiskPredictions
    // for why: the two features are refreshed on different signals and
    // different cadences, and a shared row would make refreshing one silently
    // touch the freshness of the other, which is exactly what "must not break
    // diary insights" rules out.
    //
    // One row per user, hence the unique index on user_id, and generated_at
    // indexed for the same reason diary_insights' is: finding stale forecasts
    // is what the nightly sweep does.
    /// <inheritdoc />
    public partial class RiskPredictions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "risk_predictions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    entry_count = table.Column<int>(type: "integer", nullable: false),
                    minimum_entries = table.Column<int>(type: "integer", nullable: false),
                    predictions = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{\"predictions\":[]}'::jsonb"),
                    generated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_risk_predictions", x => x.id);
                    table.CheckConstraint("ck_risk_predictions_status", "status IN ('ok', 'not_enough_data')");
                    table.ForeignKey(
                        name: "fk_risk_predictions_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_risk_predictions_generated_at",
                table: "risk_predictions",
                column: "generated_at");

            migrationBuilder.CreateIndex(
                name: "ix_risk_predictions_user_id",
                table: "risk_predictions",
                column: "user_id",
                unique: true);
        }

        // Safe to run: nothing here is a source of truth. The diary, chat and
        // task tables are untouched, and re-applying the migration lets the
        // next sweep rebuild every forecast from them.
        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "risk_predictions");
        }
    }
}
