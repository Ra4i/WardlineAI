using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    // Room for optional username + password accounts. Every column is nullable
    // and every existing row keeps all three null, so anonymous users -- which
    // is all of them before this -- are untouched and keep working exactly as
    // they did. The unique index is filtered to the rows that have a username,
    // so the anonymous majority is not in it at all.
    /// <inheritdoc />
    public partial class OptionalCredentials : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "normalized_username",
                table: "users",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "password_hash",
                table: "users",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "username",
                table: "users",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_users_normalized_username",
                table: "users",
                column: "normalized_username",
                unique: true,
                filter: "normalized_username IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_users_credentials_all_or_none",
                table: "users",
                sql: "(username IS NULL AND normalized_username IS NULL AND password_hash IS NULL) OR (username IS NOT NULL AND normalized_username IS NOT NULL AND password_hash IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_users_normalized_username",
                table: "users");

            migrationBuilder.DropCheckConstraint(
                name: "ck_users_credentials_all_or_none",
                table: "users");

            migrationBuilder.DropColumn(
                name: "normalized_username",
                table: "users");

            migrationBuilder.DropColumn(
                name: "password_hash",
                table: "users");

            migrationBuilder.DropColumn(
                name: "username",
                table: "users");
        }
    }
}
