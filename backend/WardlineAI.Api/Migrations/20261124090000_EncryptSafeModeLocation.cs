using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    // The Safe Mode location was two plain doubles; it is now encrypted like the
    // trusted contacts' details (AES-GCM, through IEncryptionService). The table
    // holds one transient row per user in Safe Mode, rewritten by the app every
    // few minutes and deleted when Safe Mode is turned off, so existing rows are
    // dropped rather than converted: a plain position cannot be encrypted in SQL,
    // and the next ping from the app writes a fresh, encrypted one. Until then an
    // alert simply carries no location, which is the honest thing to send.
    //
    // Reversible in structure: Down restores the two double columns (empty, for
    // the same reason) and removes the encrypted ones.
    /// <inheritdoc />
    public partial class EncryptSafeModeLocation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM safe_mode_locations;");

            migrationBuilder.DropColumn(
                name: "latitude",
                table: "safe_mode_locations");

            migrationBuilder.DropColumn(
                name: "longitude",
                table: "safe_mode_locations");

            migrationBuilder.AddColumn<byte[]>(
                name: "encrypted_latitude",
                table: "safe_mode_locations",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "encrypted_longitude",
                table: "safe_mode_locations",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM safe_mode_locations;");

            migrationBuilder.DropColumn(
                name: "encrypted_latitude",
                table: "safe_mode_locations");

            migrationBuilder.DropColumn(
                name: "encrypted_longitude",
                table: "safe_mode_locations");

            migrationBuilder.AddColumn<double>(
                name: "latitude",
                table: "safe_mode_locations",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "longitude",
                table: "safe_mode_locations",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);
        }
    }
}
