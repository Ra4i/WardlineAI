using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    // The "friend" mode is gone. Up first puts every row that still carries it
    // somewhere the tighter constraint accepts: a user or conversation in friend
    // mode goes back to "no mode chosen" (the app asks again on next launch), and
    // "friend" is taken out of an article's target modes. Then the two check
    // constraints stop allowing it.
    //
    // Down restores the wider constraints. It cannot restore which rows were in
    // friend mode: that information is not kept.
    /// <inheritdoc />
    public partial class RemoveFriendMode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE users SET mode = NULL WHERE mode = 'friend';");
            migrationBuilder.Sql("UPDATE conversations SET mode = NULL WHERE mode = 'friend';");
            migrationBuilder.Sql(
                "UPDATE educational_content SET target_modes = target_modes - 'friend' "
                + "WHERE target_modes @> '[\"friend\"]'::jsonb;");

            migrationBuilder.DropCheckConstraint(
                name: "ck_users_mode",
                table: "users");

            migrationBuilder.DropCheckConstraint(
                name: "ck_conversations_mode",
                table: "conversations");

            migrationBuilder.AddCheckConstraint(
                name: "ck_users_mode",
                table: "users",
                sql: "mode IS NULL OR mode IN ('problem', 'parent')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_conversations_mode",
                table: "conversations",
                sql: "mode IS NULL OR mode IN ('problem', 'parent')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_users_mode",
                table: "users");

            migrationBuilder.DropCheckConstraint(
                name: "ck_conversations_mode",
                table: "conversations");

            migrationBuilder.AddCheckConstraint(
                name: "ck_users_mode",
                table: "users",
                sql: "mode IS NULL OR mode IN ('problem', 'parent', 'friend')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_conversations_mode",
                table: "conversations",
                sql: "mode IS NULL OR mode IN ('problem', 'parent', 'friend')");
        }
    }
}
