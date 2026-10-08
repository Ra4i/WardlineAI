using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    // The four English-language resources (US, UK, GLOBAL) stop being served;
    // the rows stay. The generated diff was empty because is_active has a
    // store default of true and false is the CLR default, so these are written
    // by hand to match the model snapshot.
    /// <inheritdoc />
    public partial class DeactivateNonBulgarianCrisisResources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "crisis_resources",
                keyColumn: "id",
                keyValue: new Guid("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a01"),
                column: "is_active",
                value: false);

            migrationBuilder.UpdateData(
                table: "crisis_resources",
                keyColumn: "id",
                keyValue: new Guid("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a02"),
                column: "is_active",
                value: false);

            migrationBuilder.UpdateData(
                table: "crisis_resources",
                keyColumn: "id",
                keyValue: new Guid("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a03"),
                column: "is_active",
                value: false);

            migrationBuilder.UpdateData(
                table: "crisis_resources",
                keyColumn: "id",
                keyValue: new Guid("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a04"),
                column: "is_active",
                value: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "crisis_resources",
                keyColumn: "id",
                keyValue: new Guid("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a01"),
                column: "is_active",
                value: true);

            migrationBuilder.UpdateData(
                table: "crisis_resources",
                keyColumn: "id",
                keyValue: new Guid("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a02"),
                column: "is_active",
                value: true);

            migrationBuilder.UpdateData(
                table: "crisis_resources",
                keyColumn: "id",
                keyValue: new Guid("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a03"),
                column: "is_active",
                value: true);

            migrationBuilder.UpdateData(
                table: "crisis_resources",
                keyColumn: "id",
                keyValue: new Guid("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a04"),
                column: "is_active",
                value: true);
        }
    }
}
