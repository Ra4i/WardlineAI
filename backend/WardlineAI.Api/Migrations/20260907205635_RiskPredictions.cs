using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    public partial class RiskPredictions : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "risk_predictions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    entry_count = table.Column<int>(type: "integer", nullable: false),
                    minimum_entries = table.Column<int>(type: "integer", nullable: false),
                    predictions = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{\"predictions\":[]}'::jsonb"),
                    generated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_risk_predictions", x => x.id);
                    table.CheckConstraint("ck_risk_predictions_status", "status IN ('ok', 'not_enough_data')");
                    table.ForeignKey(
                        name: "fk_risk_predictions_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_risk_predictions_generated_at",
                table: "risk_predictions",
                column: "generated_at");

            migrationBuilder.CreateIndex(
                name: "ix_risk_predictions_user_id",
                table: "risk_predictions",
                column: "user_id",
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "risk_predictions");
        }
    }
}
