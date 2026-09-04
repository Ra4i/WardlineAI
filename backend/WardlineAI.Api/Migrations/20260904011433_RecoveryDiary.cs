using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    // Reshapes journal_entries from the initial schema's generic note into the
    // recovery diary: mood, craving, whether they used, triggers, what helped.
    //
    // The old and new shapes hold different facts, and there is no honest
    // conversion between them — a free-text note with the word "лошо" in a mood
    // column is not a 2 on a five-point scale, and guessing one would put
    // invented data in front of TASK-015. The table has never been written to
    // (no endpoint existed until this change), so the rows are cleared rather
    // than converted, and the columns are then replaced outright.
    //
    // The mood column is dropped and re-added rather than altered for a second
    // reason: Postgres refuses ALTER COLUMN ... TYPE integer from varchar
    // without a USING clause, so the scaffolded AlterColumn would have failed
    // on every database it ran against.
    public partial class RecoveryDiary : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Nothing has ever written here; see the note above on why these
            // rows cannot be carried across.
            migrationBuilder.Sql("DELETE FROM journal_entries;");

            migrationBuilder.DropIndex(
                name: "ix_journal_entries_user_id",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "content",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "mood",
                table: "journal_entries");

            // No column defaults on the two scales. Every write sets them, and a
            // DEFAULT 0 would leave the database willing to accept a mood of 0
            // — a value DiaryScales calls implausible and TASK-015 would read
            // as real.
            migrationBuilder.AddColumn<int>(
                name: "mood",
                table: "journal_entries",
                type: "integer",
                nullable: false);

            migrationBuilder.AddColumn<int>(
                name: "craving",
                table: "journal_entries",
                type: "integer",
                nullable: false);

            migrationBuilder.AddColumn<bool>(
                name: "used_today",
                table: "journal_entries",
                type: "boolean",
                nullable: false);

            migrationBuilder.AddColumn<string>(
                name: "client_entry_id",
                table: "journal_entries",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "note",
                table: "journal_entries",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "triggers",
                table: "journal_entries",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'{\"tags\":[]}'::jsonb");

            migrationBuilder.AddColumn<string>(
                name: "what_helped",
                table: "journal_entries",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'{\"tags\":[]}'::jsonb");

            // Not part of the diary. A seed label was edited in SeedData without
            // a migration to carry it, so the model snapshot has been out of
            // step since; scaffolding this migration picked the difference up.
            // Left in rather than dropped, because removing it would leave the
            // snapshot claiming a value the database does not have and the next
            // migration would scaffold it again.
            migrationBuilder.UpdateData(
                table: "risk_assessment_questions",
                keyColumn: "id",
                keyValue: new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0009"),
                column: "options",
                value: "[{\"value\":0,\"label\":\"\\u0421 \\u043F\\u0440\\u0438\\u044F\\u0442\\u0435\\u043B\\u0438, \\u043A\\u043E\\u0438\\u0442\\u043E \\u043D\\u0435 \\u0443\\u043F\\u043E\\u0442\\u0440\\u0435\\u0431\\u044F\\u0432\\u0430\\u0442 \\u0430\\u043B\\u043A\\u043E\\u0445\\u043E\\u043B/\\u043D\\u0430\\u0440\\u043A\\u043E\\u0442\\u0438\\u0446\\u0438\"},{\"value\":1,\"label\":\"\\u0412 \\u0441\\u043C\\u0435\\u0441\\u0435\\u043D\\u0430 \\u043A\\u043E\\u043C\\u043F\\u0430\\u043D\\u0438\\u044F\"},{\"value\":2,\"label\":\"\\u0421\\u0430\\u043C(\\u0430)\"},{\"value\":3,\"label\":\"\\u0421 \\u043F\\u0440\\u0438\\u044F\\u0442\\u0435\\u043B\\u0438, \\u043A\\u043E\\u0438\\u0442\\u043E \\u0443\\u043F\\u043E\\u0442\\u0440\\u0435\\u0431\\u044F\\u0432\\u0430\\u0442 \\u0430\\u043B\\u043A\\u043E\\u0445\\u043E\\u043B/\\u043D\\u0430\\u0440\\u043A\\u043E\\u0442\\u0438\\u0446\\u0438\"}]");

            migrationBuilder.CreateIndex(
                name: "ix_journal_entries_user_id_entry_date",
                table: "journal_entries",
                columns: new[] { "user_id", "entry_date" });

            // What makes a retried write safe: one row per (user, client id),
            // filtered so entries created without one are unaffected.
            migrationBuilder.CreateIndex(
                name: "ix_journal_entries_user_id_client_entry_id",
                table: "journal_entries",
                columns: new[] { "user_id", "client_entry_id" },
                unique: true,
                filter: "client_entry_id IS NOT NULL");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Same reasoning in reverse: a diary entry cannot be turned back
            // into a note, so the rows go rather than being invented.
            migrationBuilder.Sql("DELETE FROM journal_entries;");

            migrationBuilder.DropIndex(
                name: "ix_journal_entries_user_id_client_entry_id",
                table: "journal_entries");

            migrationBuilder.DropIndex(
                name: "ix_journal_entries_user_id_entry_date",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "client_entry_id",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "craving",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "mood",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "note",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "triggers",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "used_today",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "what_helped",
                table: "journal_entries");

            migrationBuilder.AddColumn<string>(
                name: "mood",
                table: "journal_entries",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "content",
                table: "journal_entries",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.UpdateData(
                table: "risk_assessment_questions",
                keyColumn: "id",
                keyValue: new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0009"),
                column: "options",
                value: "[{\"value\":0,\"label\":\"\\u0421 \\u043F\\u0440\\u0438\\u044F\\u0442\\u0435\\u043B\\u0438, \\u043A\\u043E\\u0438\\u0442\\u043E \\u043D\\u0435 \\u0443\\u043F\\u043E\\u0442\\u0440\\u0435\\u0431\\u044F\\u0432\\u0430\\u0442\"},{\"value\":1,\"label\":\"\\u0412 \\u0441\\u043C\\u0435\\u0441\\u0435\\u043D\\u0430 \\u043A\\u043E\\u043C\\u043F\\u0430\\u043D\\u0438\\u044F\"},{\"value\":2,\"label\":\"\\u0421\\u0430\\u043C(\\u0430)\"},{\"value\":3,\"label\":\"\\u0421 \\u043F\\u0440\\u0438\\u044F\\u0442\\u0435\\u043B\\u0438, \\u043A\\u043E\\u0438\\u0442\\u043E \\u0443\\u043F\\u043E\\u0442\\u0440\\u0435\\u0431\\u044F\\u0432\\u0430\\u0442\"}]");

            migrationBuilder.CreateIndex(
                name: "ix_journal_entries_user_id",
                table: "journal_entries",
                column: "user_id");
        }
    }
}
