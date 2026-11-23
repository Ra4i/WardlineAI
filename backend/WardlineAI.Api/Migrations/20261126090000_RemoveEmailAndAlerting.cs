using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    // WardlineAI no longer sends anything to anyone: Safe Mode and the SOS button
    // are on-device only (the app opens a "Help now" screen and the person calls
    // or texts a contact from their own phone). Everything the server kept for
    // alerting goes, in this one migration:
    //
    //   dropped tables   safe_mode_contacts, safe_mode_locations,
    //                    safe_mode_statuses, sos_events
    //   dropped column   trusted_contacts.encrypted_email
    //   deleted rows     the "reached_out" badge (and every user_badges row that
    //                    awards it), whose only condition was a count of sos_events
    //
    // DATA IS LOST ON UP and is not recovered by Down: the contact e-mail
    // addresses, the stored locations, the Safe Mode settings, the SOS history and
    // the awards of the "reached_out" badge are all deleted.
    //
    // Down restores the structure only. It re-creates the four tables empty,
    // re-adds trusted_contacts.encrypted_email as a nullable column (empty), and
    // re-inserts the "reached_out" badge definition, but NOT the awards of it.
    /// <inheritdoc />
    public partial class RemoveEmailAndAlerting : Migration
    {
        private static readonly Guid ReachedOutBadgeId = new("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e04");

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "safe_mode_contacts");
            migrationBuilder.DropTable(name: "safe_mode_locations");
            migrationBuilder.DropTable(name: "safe_mode_statuses");
            migrationBuilder.DropTable(name: "sos_events");

            migrationBuilder.DropColumn(
                name: "encrypted_email",
                table: "trusted_contacts");

            migrationBuilder.DeleteData(
                table: "user_badges",
                keyColumn: "badge_id",
                keyValue: ReachedOutBadgeId);

            migrationBuilder.DeleteData(
                table: "badges",
                keyColumn: "id",
                keyValue: ReachedOutBadgeId);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "encrypted_email",
                table: "trusted_contacts",
                type: "bytea",
                nullable: true);

            migrationBuilder.InsertData(
                table: "badges",
                columns: new[] { "id", "code", "conditions", "created_at", "description", "icon_url", "name", "updated_at" },
                values: new object[]
                {
                    ReachedOutBadgeId,
                    "reached_out",
                    "{\"sos_events_count\":1}",
                    new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                    "Използва SOS функцията, за да потърсиш помощ, когато имаше нужда.",
                    null,
                    "Потърси помощ",
                    new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                });

            migrationBuilder.CreateTable(
                name: "sos_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    details = table.Column<string>(type: "text", nullable: true),
                    triggered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    notification_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    notification_attempts = table.Column<int>(type: "integer", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sos_events", x => x.id);
                    table.ForeignKey(
                        name: "fk_sos_events_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "safe_mode_statuses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    activated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    inactivity_threshold_minutes = table.Column<int>(type: "integer", nullable: false),
                    last_activity_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_alert_sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    pending_notice = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_safe_mode_statuses", x => x.id);
                    table.ForeignKey(
                        name: "fk_safe_mode_statuses_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "safe_mode_locations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    encrypted_latitude = table.Column<byte[]>(type: "bytea", nullable: false),
                    encrypted_longitude = table.Column<byte[]>(type: "bytea", nullable: false),
                    recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_safe_mode_locations", x => x.id);
                    table.ForeignKey(
                        name: "fk_safe_mode_locations_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "safe_mode_contacts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    safe_mode_status_id = table.Column<Guid>(type: "uuid", nullable: false),
                    trusted_contact_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_safe_mode_contacts", x => x.id);
                    table.ForeignKey(
                        name: "fk_safe_mode_contacts_safe_mode_statuses_safe_mode_status_id",
                        column: x => x.safe_mode_status_id,
                        principalTable: "safe_mode_statuses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_safe_mode_contacts_trusted_contacts_trusted_contact_id",
                        column: x => x.trusted_contact_id,
                        principalTable: "trusted_contacts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_sos_events_user_id",
                table: "sos_events",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_safe_mode_statuses_is_active_last_activity_at",
                table: "safe_mode_statuses",
                columns: new[] { "is_active", "last_activity_at" });

            migrationBuilder.CreateIndex(
                name: "ix_safe_mode_statuses_user_id",
                table: "safe_mode_statuses",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_safe_mode_locations_user_id",
                table: "safe_mode_locations",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_safe_mode_contacts_safe_mode_status_id_trusted_contact_id",
                table: "safe_mode_contacts",
                columns: new[] { "safe_mode_status_id", "trusted_contact_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_safe_mode_contacts_trusted_contact_id",
                table: "safe_mode_contacts",
                column: "trusted_contact_id");
        }
    }
}
