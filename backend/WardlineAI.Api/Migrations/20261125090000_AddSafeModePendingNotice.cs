using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    // When the last designated contact is deleted while Safe Mode is on, the
    // server turns Safe Mode off. This column remembers that it did, so the app
    // can tell the person the next time it loads the status. Existing rows get
    // NULL (no notice), which is correct: nothing was turned off for them.
    /// <inheritdoc />
    public partial class AddSafeModePendingNotice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "pending_notice",
                table: "safe_mode_statuses",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "pending_notice",
                table: "safe_mode_statuses");
        }
    }
}
