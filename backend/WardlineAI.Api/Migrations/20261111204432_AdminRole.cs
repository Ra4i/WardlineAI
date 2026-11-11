using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    // One role per user, so education content can be managed from /admin rather
    // than by a redeploy. NOT NULL with a 'user' default, which is what every
    // row that already exists becomes -- nobody gains anything by this
    // migration, and only the seed-admin command ever writes 'admin'. The check
    // constraint means the database refuses a role the API does not know, so
    // neither an UPDATE by hand nor a future bug can invent a privilege level.
    //
    // Reversible: Down drops the constraint and then the column, and nothing
    // else depends on either, so a rollback leaves the table as it was.
    /// <inheritdoc />
    public partial class AdminRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "role",
                table: "users",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "user");

            migrationBuilder.AddCheckConstraint(
                name: "ck_users_role",
                table: "users",
                sql: "role IN ('user', 'admin')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_users_role",
                table: "users");

            migrationBuilder.DropColumn(
                name: "role",
                table: "users");
        }
    }
}
