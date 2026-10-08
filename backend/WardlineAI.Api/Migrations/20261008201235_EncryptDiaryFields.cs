using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    /// <inheritdoc />
    public partial class EncryptDiaryFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Destructive on purpose: the plaintext note and tags cannot be turned
            // into ciphertext in SQL (the key lives in the application), and no real
            // diary data exists yet (assumption A3). Existing rows keep their mood,
            // craving and date, and lose their note and tags.
            migrationBuilder.DropColumn(
                name: "note",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "triggers",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "what_helped",
                table: "journal_entries");

            migrationBuilder.AddColumn<byte[]>(
                name: "encrypted_note",
                table: "journal_entries",
                type: "bytea",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "encrypted_triggers",
                table: "journal_entries",
                type: "bytea",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "encrypted_what_helped",
                table: "journal_entries",
                type: "bytea",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Restores the columns, not their contents: ciphertext is not turned
            // back into text here, so notes and tags written since are lost.
            migrationBuilder.DropColumn(
                name: "encrypted_note",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "encrypted_triggers",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "encrypted_what_helped",
                table: "journal_entries");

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
        }
    }
}
