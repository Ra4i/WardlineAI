using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    // Room for the drug A–Z: a "substance" content type and a display order, so
    // its entries come back in the order of Data/Education/substances.json. The
    // rows themselves are written at startup by SubstanceContentSeeder.
    /// <inheritdoc />
    public partial class AddSubstanceContentType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_educational_content_content_type",
                table: "educational_content");

            migrationBuilder.AddColumn<int>(
                name: "display_order",
                table: "educational_content",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.UpdateData(
                table: "educational_content",
                keyColumn: "id",
                keyValue: new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d01"),
                column: "display_order",
                value: 0);

            migrationBuilder.UpdateData(
                table: "educational_content",
                keyColumn: "id",
                keyValue: new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d02"),
                column: "display_order",
                value: 0);

            migrationBuilder.UpdateData(
                table: "educational_content",
                keyColumn: "id",
                keyValue: new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d03"),
                column: "display_order",
                value: 0);

            migrationBuilder.UpdateData(
                table: "educational_content",
                keyColumn: "id",
                keyValue: new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d04"),
                column: "display_order",
                value: 0);

            migrationBuilder.UpdateData(
                table: "educational_content",
                keyColumn: "id",
                keyValue: new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d05"),
                column: "display_order",
                value: 0);

            migrationBuilder.AddCheckConstraint(
                name: "ck_educational_content_content_type",
                table: "educational_content",
                sql: "content_type IN ('video', 'story', 'simulation', 'quiz', 'testimonial', 'substance')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_educational_content_content_type",
                table: "educational_content");

            migrationBuilder.DropColumn(
                name: "display_order",
                table: "educational_content");

            // Seeded A–Z rows would violate the narrower constraint. They are
            // app content, not user data, and the seeder writes them again.
            migrationBuilder.Sql("DELETE FROM educational_content WHERE content_type = 'substance';");

            migrationBuilder.AddCheckConstraint(
                name: "ck_educational_content_content_type",
                table: "educational_content",
                sql: "content_type IN ('video', 'story', 'simulation', 'quiz', 'testimonial')");
        }
    }
}
