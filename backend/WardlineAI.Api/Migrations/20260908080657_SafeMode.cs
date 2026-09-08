using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    /// <inheritdoc />
    public partial class SafeMode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "safe_mode_locations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    latitude = table.Column<double>(type: "double precision", nullable: false),
                    longitude = table.Column<double>(type: "double precision", nullable: false),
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
                name: "ix_safe_mode_contacts_safe_mode_status_id_trusted_contact_id",
                table: "safe_mode_contacts",
                columns: new[] { "safe_mode_status_id", "trusted_contact_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_safe_mode_contacts_trusted_contact_id",
                table: "safe_mode_contacts",
                column: "trusted_contact_id");

            migrationBuilder.CreateIndex(
                name: "ix_safe_mode_locations_user_id",
                table: "safe_mode_locations",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_safe_mode_statuses_is_active_last_activity_at",
                table: "safe_mode_statuses",
                columns: new[] { "is_active", "last_activity_at" });

            migrationBuilder.CreateIndex(
                name: "ix_safe_mode_statuses_user_id",
                table: "safe_mode_statuses",
                column: "user_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "safe_mode_contacts");

            migrationBuilder.DropTable(
                name: "safe_mode_locations");

            migrationBuilder.DropTable(
                name: "safe_mode_statuses");
        }
    }
}
