using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    public partial class ProgressSnapshotRollups : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_progress_snapshots_user_id",
                table: "progress_snapshots");

            migrationBuilder.DropColumn(
                name: "metrics",
                table: "progress_snapshots");

            migrationBuilder.AddColumn<int>(
                name: "activity_minutes",
                table: "progress_snapshots",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "craving",
                table: "progress_snapshots",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "mood",
                table: "progress_snapshots",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "sleep_hours",
                table: "progress_snapshots",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "tasks_completed",
                table: "progress_snapshots",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "tasks_total",
                table: "progress_snapshots",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                table: "progress_snapshots",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<bool>(
                name: "used_today",
                table: "progress_snapshots",
                type: "boolean",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_progress_snapshots_user_id_snapshot_date",
                table: "progress_snapshots",
                columns: new[] { "user_id", "snapshot_date" },
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_progress_snapshots_user_id_snapshot_date",
                table: "progress_snapshots");

            migrationBuilder.DropColumn(
                name: "activity_minutes",
                table: "progress_snapshots");

            migrationBuilder.DropColumn(
                name: "craving",
                table: "progress_snapshots");

            migrationBuilder.DropColumn(
                name: "mood",
                table: "progress_snapshots");

            migrationBuilder.DropColumn(
                name: "sleep_hours",
                table: "progress_snapshots");

            migrationBuilder.DropColumn(
                name: "tasks_completed",
                table: "progress_snapshots");

            migrationBuilder.DropColumn(
                name: "tasks_total",
                table: "progress_snapshots");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "progress_snapshots");

            migrationBuilder.DropColumn(
                name: "used_today",
                table: "progress_snapshots");

            migrationBuilder.AddColumn<string>(
                name: "metrics",
                table: "progress_snapshots",
                type: "jsonb",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_progress_snapshots_user_id",
                table: "progress_snapshots",
                column: "user_id");
        }
    }
}
