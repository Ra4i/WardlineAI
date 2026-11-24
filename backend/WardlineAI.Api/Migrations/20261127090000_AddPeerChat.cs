using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    // The parents' peer-support chat: one table of messages and one of reports.
    //
    //   peer_messages         id (identity), user_id, pseudonym, encrypted_body,
    //                         created_at, hidden
    //   peer_message_reports  (message_id, reporter_id) primary key, created_at;
    //                         message_id cascades, so deleting a message (the
    //                         retention job, an admin, the author leaving)
    //                         deletes its reports
    //
    // Up only adds: no existing table or row is touched.
    //
    // DOWN DROPS BOTH TABLES AND EVERY MESSAGE AND REPORT IN THEM. Nothing is
    // kept or recoverable afterwards. That is the same thing the retention job
    // does to every message after PeerChat:RetentionDays, so what is lost is
    // at most two weeks of a chat that is not meant to be kept.
    /// <inheritdoc />
    public partial class AddPeerChat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "peer_messages",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pseudonym = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    encrypted_body = table.Column<byte[]>(type: "bytea", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    hidden = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_peer_messages", x => x.id);
                    table.ForeignKey(
                        name: "fk_peer_messages_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "peer_message_reports",
                columns: table => new
                {
                    message_id = table.Column<long>(type: "bigint", nullable: false),
                    reporter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_peer_message_reports", x => new { x.message_id, x.reporter_id });
                    table.ForeignKey(
                        name: "fk_peer_message_reports_peer_messages_message_id",
                        column: x => x.message_id,
                        principalTable: "peer_messages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_peer_message_reports_users_reporter_id",
                        column: x => x.reporter_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_peer_messages_created_at",
                table: "peer_messages",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_peer_messages_user_id",
                table: "peer_messages",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_peer_message_reports_reporter_id",
                table: "peer_message_reports",
                column: "reporter_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "peer_message_reports");

            migrationBuilder.DropTable(name: "peer_messages");
        }
    }
}
