using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    /// <inheritdoc />
    public partial class RiskPredictionMlClassification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "predictions",
                table: "risk_predictions");

            migrationBuilder.RenameColumn(
                name: "minimum_entries",
                table: "risk_predictions",
                newName: "minimum_days");

            migrationBuilder.RenameColumn(
                name: "entry_count",
                table: "risk_predictions",
                newName: "days_provided");

            migrationBuilder.AddColumn<double>(
                name: "confidence",
                table: "risk_predictions",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "prediction",
                table: "risk_predictions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "strategy",
                table: "risk_predictions",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "confidence",
                table: "risk_predictions");

            migrationBuilder.DropColumn(
                name: "prediction",
                table: "risk_predictions");

            migrationBuilder.DropColumn(
                name: "strategy",
                table: "risk_predictions");

            migrationBuilder.RenameColumn(
                name: "minimum_days",
                table: "risk_predictions",
                newName: "minimum_entries");

            migrationBuilder.RenameColumn(
                name: "days_provided",
                table: "risk_predictions",
                newName: "entry_count");

            migrationBuilder.AddColumn<string>(
                name: "predictions",
                table: "risk_predictions",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'{\"predictions\":[]}'::jsonb");
        }
    }
}
