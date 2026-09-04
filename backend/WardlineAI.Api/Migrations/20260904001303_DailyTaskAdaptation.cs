using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    // Daily task adaptation: what a task came from, and when a plan last grew.
    //
    // The two single-column indexes dropped here are not lost — EF created them
    // for the foreign keys, and each is replaced by a composite index leading
    // with the same column, which serves the FK lookup just as well. Down puts
    // them back so the migration reverses cleanly.
    public partial class DailyTaskAdaptation : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_action_plans_user_id",
                table: "action_plans");

            migrationBuilder.DropIndex(
                name: "ix_action_plan_tasks_action_plan_id",
                table: "action_plan_tasks");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_adapted_at",
                table: "action_plans",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tag",
                table: "action_plan_tasks",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "template_id",
                table: "action_plan_tasks",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_action_plans_status_last_adapted_at",
                table: "action_plans",
                columns: new[] { "status", "last_adapted_at" });

            migrationBuilder.CreateIndex(
                name: "ix_action_plans_user_id_status",
                table: "action_plans",
                columns: new[] { "user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_action_plan_tasks_action_plan_id_due_date",
                table: "action_plan_tasks",
                columns: new[] { "action_plan_id", "due_date" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_action_plans_status_last_adapted_at",
                table: "action_plans");

            migrationBuilder.DropIndex(
                name: "ix_action_plans_user_id_status",
                table: "action_plans");

            migrationBuilder.DropIndex(
                name: "ix_action_plan_tasks_action_plan_id_due_date",
                table: "action_plan_tasks");

            migrationBuilder.DropColumn(
                name: "last_adapted_at",
                table: "action_plans");

            migrationBuilder.DropColumn(
                name: "tag",
                table: "action_plan_tasks");

            migrationBuilder.DropColumn(
                name: "template_id",
                table: "action_plan_tasks");

            migrationBuilder.CreateIndex(
                name: "ix_action_plans_user_id",
                table: "action_plans",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_action_plan_tasks_action_plan_id",
                table: "action_plan_tasks",
                column: "action_plan_id");
        }
    }
}
