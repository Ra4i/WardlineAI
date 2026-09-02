using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    public partial class UserPreferences : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Must come first: SET NOT NULL fails outright if any row still
            // holds null, and Npgsql does not backfill on its own.
            migrationBuilder.Sql(
                """
                UPDATE users
                SET preferences = '{"notificationsEnabled":true,"safeModeDefault":false,"appLockEnabled":false,"language":"bg"}'::jsonb
                WHERE preferences IS NULL
                """);

            migrationBuilder.AlterColumn<string>(
                name: "preferences",
                table: "users",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'{\"notificationsEnabled\":true,\"safeModeDefault\":false,\"appLockEnabled\":false,\"language\":\"bg\"}'::jsonb",
                oldClrType: typeof(string),
                oldType: "jsonb",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "preferences",
                table: "users",
                type: "jsonb",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "jsonb",
                oldDefaultValueSql: "'{\"notificationsEnabled\":true,\"safeModeDefault\":false,\"appLockEnabled\":false,\"language\":\"bg\"}'::jsonb");
        }
    }
}
