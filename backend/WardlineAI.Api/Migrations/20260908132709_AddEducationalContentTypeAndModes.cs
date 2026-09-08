using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace WardlineAI.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddEducationalContentTypeAndModes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "target_modes",
                table: "educational_content",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'[]'::jsonb",
                oldClrType: typeof(string),
                oldType: "jsonb",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "content_type",
                table: "educational_content",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.InsertData(
                table: "educational_content",
                columns: new[] { "id", "body", "category", "content_type", "created_at", "is_published", "slug", "target_modes", "title", "updated_at" },
                values: new object[,]
                {
                    { new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d01"), "{\"url\":\"https://example.org/videos/triggers.mp4\",\"durationSeconds\":180}", "Основи", "video", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "kakvo-e-triger", "[\"problem\"]", "Какво е тригер?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d02"), "{\"paragraphs\":[\"Денят започна спокойно.\",\"После нещо го провокира.\",\"Той спря и потърси помощ, вместо да продължи по стария начин.\"]}", "Възстановяване", "story", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "edin-truden-den", "[\"problem\"]", "Един труден ден", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d03"), "{\"steps\":[{\"prompt\":\"Забелязваш признаци на криза. Какво правиш първо?\",\"choices\":[\"Питаш спокойно как е\",\"Веднага звъниш на всички\"]},{\"prompt\":\"Той не иска да говори. Какво следва?\",\"choices\":[\"Оставяш пространство и оставаш наблизо\",\"Настояваш веднага\"]}]}", "Практика", "simulation", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "kak-da-reagirash-v-kriza", "[\"problem\",\"parent\"]", "Как да реагираш в криза", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d04"), "{\"questions\":[{\"prompt\":\"Кое е първата стъпка при криза?\",\"options\":[\"Изслушване\",\"Игнориране\"],\"correctIndex\":0}]}", "Основи", "quiz", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "proveri-znaniyata-si", "[]", "Провери знанията си", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d05"), "{\"quote\":\"Пътят не беше лесен, но не бях сам(а) в него.\",\"author\":\"Анонимен родител\"}", "Истории", "testimonial", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "ne-sym-sam-v-tova", "[\"parent\",\"friend\"]", "Не съм сам(а) в това", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_educational_content_content_type",
                table: "educational_content",
                sql: "content_type IN ('video', 'story', 'simulation', 'quiz', 'testimonial')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_educational_content_content_type",
                table: "educational_content");

            migrationBuilder.DeleteData(
                table: "educational_content",
                keyColumn: "id",
                keyValue: new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d01"));

            migrationBuilder.DeleteData(
                table: "educational_content",
                keyColumn: "id",
                keyValue: new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d02"));

            migrationBuilder.DeleteData(
                table: "educational_content",
                keyColumn: "id",
                keyValue: new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d03"));

            migrationBuilder.DeleteData(
                table: "educational_content",
                keyColumn: "id",
                keyValue: new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d04"));

            migrationBuilder.DeleteData(
                table: "educational_content",
                keyColumn: "id",
                keyValue: new Guid("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d05"));

            migrationBuilder.DropColumn(
                name: "content_type",
                table: "educational_content");

            migrationBuilder.AlterColumn<string>(
                name: "target_modes",
                table: "educational_content",
                type: "jsonb",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "jsonb",
                oldDefaultValueSql: "'[]'::jsonb");
        }
    }
}
