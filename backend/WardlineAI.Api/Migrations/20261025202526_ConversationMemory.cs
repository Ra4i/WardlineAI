using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    /// <inheritdoc />
    public partial class ConversationMemory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "mode",
                table: "conversations",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "summary",
                table: "conversations",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "summary_up_to",
                table: "conversations",
                type: "timestamp with time zone",
                nullable: true);

            // Conversations from before per-persona chats belong to the
            // persona their user is in now, so reopening the chat resumes them.
            migrationBuilder.Sql(
                """
                UPDATE conversations AS c
                SET mode = u.mode
                FROM users AS u
                WHERE c.user_id = u.id AND c.mode IS NULL;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_conversations_mode",
                table: "conversations",
                sql: "mode IS NULL OR mode IN ('problem', 'parent', 'friend')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_conversations_mode",
                table: "conversations");

            migrationBuilder.DropColumn(
                name: "mode",
                table: "conversations");

            migrationBuilder.DropColumn(
                name: "summary",
                table: "conversations");

            migrationBuilder.DropColumn(
                name: "summary_up_to",
                table: "conversations");
        }
    }
}
