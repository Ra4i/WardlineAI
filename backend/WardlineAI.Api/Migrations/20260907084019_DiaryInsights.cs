using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    public partial class DiaryInsights : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "diary_insights",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    entry_count = table.Column<int>(type: "integer", nullable: false),
                    minimum_entries = table.Column<int>(type: "integer", nullable: false),
                    insights = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{\"insights\":[]}'::jsonb"),
                    generated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_diary_insights", x => x.id);
                    table.CheckConstraint("ck_diary_insights_status", "status IN ('ok', 'not_enough_data')");
                    table.ForeignKey(
                        name: "fk_diary_insights_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_diary_insights_generated_at",
                table: "diary_insights",
                column: "generated_at");

            migrationBuilder.CreateIndex(
                name: "ix_diary_insights_user_id",
                table: "diary_insights",
                column: "user_id",
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "diary_insights");
        }
    }
}
