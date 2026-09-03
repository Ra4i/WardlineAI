using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace WardlineAI.Api.Migrations
{
    /// <inheritdoc />
    public partial class RiskAssessmentQuestions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "risk_assessment_questions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    dimension = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    prompt = table.Column<string>(type: "text", nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    options = table.Column<string>(type: "jsonb", nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_risk_assessment_questions", x => x.id);
                    table.CheckConstraint("ck_risk_assessment_questions_dimension", "dimension IN ('substance_use_frequency', 'mental_state', 'family_environment', 'school_problems', 'social_contacts', 'depressive_symptoms')");
                    table.CheckConstraint("ck_risk_assessment_questions_kind", "kind IN ('scale', 'choice')");
                });

            migrationBuilder.InsertData(
                table: "risk_assessment_questions",
                columns: new[] { "id", "created_at", "dimension", "display_order", "is_active", "kind", "options", "prompt", "updated_at" },
                values: new object[,]
                {
                    { new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "substance_use_frequency", 10, true, "scale", "[{\"value\":0,\"label\":\"\\u041D\\u0438\\u043A\\u043E\\u0433\\u0430\"},{\"value\":1,\"label\":\"\\u0412\\u0435\\u0434\\u043D\\u044A\\u0436 \\u0438\\u043B\\u0438 \\u0434\\u0432\\u0430 \\u043F\\u044A\\u0442\\u0438\"},{\"value\":2,\"label\":\"\\u041D\\u044F\\u043A\\u043E\\u043B\\u043A\\u043E \\u043F\\u044A\\u0442\\u0438 \\u043C\\u0435\\u0441\\u0435\\u0447\\u043D\\u043E\"},{\"value\":3,\"label\":\"\\u0421\\u0435\\u0434\\u043C\\u0438\\u0447\\u043D\\u043E \\u0438\\u043B\\u0438 \\u043F\\u043E-\\u0447\\u0435\\u0441\\u0442\\u043E\"}]", "Колко често си употребявал(а) алкохол или други вещества през последния месец?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0002"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "substance_use_frequency", 20, true, "scale", "[{\"value\":0,\"label\":\"\\u041D\\u0438\\u043A\\u043E\\u0433\\u0430\"},{\"value\":1,\"label\":\"\\u0420\\u044F\\u0434\\u043A\\u043E\"},{\"value\":2,\"label\":\"\\u041F\\u043E\\u043D\\u044F\\u043A\\u043E\\u0433\\u0430\"},{\"value\":3,\"label\":\"\\u0427\\u0435\\u0441\\u0442\\u043E\"}]", "Случвало ли се е да употребиш повече, отколкото си възнамерявал(а)?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0003"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "mental_state", 30, true, "scale", "[{\"value\":0,\"label\":\"\\u0421\\u043F\\u043E\\u043A\\u043E\\u0439\\u043D\\u043E\"},{\"value\":1,\"label\":\"\\u041F\\u043E-\\u0441\\u043A\\u043E\\u0440\\u043E \\u0434\\u043E\\u0431\\u0440\\u043E\"},{\"value\":2,\"label\":\"\\u041F\\u0440\\u043E\\u043C\\u0435\\u043D\\u043B\\u0438\\u0432\\u043E\"},{\"value\":3,\"label\":\"\\u0422\\u0435\\u0436\\u043A\\u043E\"}]", "Как би описал(а) настроението си през последните две седмици?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0004"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "mental_state", 40, true, "scale", "[{\"value\":0,\"label\":\"\\u041D\\u0438\\u043A\\u043E\\u0433\\u0430\"},{\"value\":1,\"label\":\"\\u0420\\u044F\\u0434\\u043A\\u043E\"},{\"value\":2,\"label\":\"\\u041F\\u043E\\u043D\\u044F\\u043A\\u043E\\u0433\\u0430\"},{\"value\":3,\"label\":\"\\u041F\\u043E\\u0447\\u0442\\u0438 \\u0432\\u0441\\u0435\\u043A\\u0438 \\u0434\\u0435\\u043D\"}]", "Колко често се чувстваш тревожен(а) или напрегнат(а)?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0005"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "family_environment", 50, true, "scale", "[{\"value\":0,\"label\":\"\\u041D\\u0438\\u043A\\u043E\\u0433\\u0430\"},{\"value\":1,\"label\":\"\\u0420\\u044F\\u0434\\u043A\\u043E\"},{\"value\":2,\"label\":\"\\u041F\\u043E\\u043D\\u044F\\u043A\\u043E\\u0433\\u0430\"},{\"value\":3,\"label\":\"\\u0427\\u0435\\u0441\\u0442\\u043E\"}]", "Колко често има напрежение или конфликти вкъщи?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0006"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "family_environment", 60, true, "scale", "[{\"value\":0,\"label\":\"\\u0414\\u0430, \\u0432\\u0438\\u043D\\u0430\\u0433\\u0438\"},{\"value\":1,\"label\":\"\\u0414\\u0430, \\u043E\\u0431\\u0438\\u043A\\u043D\\u043E\\u0432\\u0435\\u043D\\u043E\"},{\"value\":2,\"label\":\"\\u0420\\u044F\\u0434\\u043A\\u043E\"},{\"value\":3,\"label\":\"\\u041D\\u0435\"}]", "Имаш ли възрастен вкъщи, на когото можеш да разчиташ?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0007"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "school_problems", 70, true, "scale", "[{\"value\":0,\"label\":\"\\u041D\\u0438\\u043A\\u043E\\u0433\\u0430\"},{\"value\":1,\"label\":\"\\u0420\\u044F\\u0434\\u043A\\u043E\"},{\"value\":2,\"label\":\"\\u041F\\u043E\\u043D\\u044F\\u043A\\u043E\\u0433\\u0430\"},{\"value\":3,\"label\":\"\\u0427\\u0435\\u0441\\u0442\\u043E\"}]", "Колко често отсъстваш от училище без основателна причина?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0008"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "school_problems", 80, true, "choice", "[{\"value\":0,\"label\":\"\\u0421\\u043F\\u0440\\u0430\\u0432\\u044F\\u043C \\u0441\\u0435 \\u0434\\u043E\\u0431\\u0440\\u0435\"},{\"value\":1,\"label\":\"\\u0418\\u043C\\u0430\\u043C \\u043F\\u0440\\u043E\\u0431\\u043B\\u0435\\u043C\\u0438 \\u0441 \\u043E\\u0446\\u0435\\u043D\\u043A\\u0438\\u0442\\u0435\"},{\"value\":2,\"label\":\"\\u0418\\u043C\\u0430\\u043C \\u043F\\u0440\\u043E\\u0431\\u043B\\u0435\\u043C\\u0438 \\u0441 \\u043F\\u043E\\u0432\\u0435\\u0434\\u0435\\u043D\\u0438\\u0435\\u0442\\u043E\"},{\"value\":3,\"label\":\"\\u041D\\u0435 \\u0445\\u043E\\u0434\\u044F \\u0440\\u0435\\u0434\\u043E\\u0432\\u043D\\u043E\"}]", "Кое описва най-добре положението ти в училище сега?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0009"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "social_contacts", 90, true, "choice", "[{\"value\":0,\"label\":\"\\u0421 \\u043F\\u0440\\u0438\\u044F\\u0442\\u0435\\u043B\\u0438, \\u043A\\u043E\\u0438\\u0442\\u043E \\u043D\\u0435 \\u0443\\u043F\\u043E\\u0442\\u0440\\u0435\\u0431\\u044F\\u0432\\u0430\\u0442\"},{\"value\":1,\"label\":\"\\u0412 \\u0441\\u043C\\u0435\\u0441\\u0435\\u043D\\u0430 \\u043A\\u043E\\u043C\\u043F\\u0430\\u043D\\u0438\\u044F\"},{\"value\":2,\"label\":\"\\u0421\\u0430\\u043C(\\u0430)\"},{\"value\":3,\"label\":\"\\u0421 \\u043F\\u0440\\u0438\\u044F\\u0442\\u0435\\u043B\\u0438, \\u043A\\u043E\\u0438\\u0442\\u043E \\u0443\\u043F\\u043E\\u0442\\u0440\\u0435\\u0431\\u044F\\u0432\\u0430\\u0442\"}]", "С кого прекарваш най-много от свободното си време?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0010"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "social_contacts", 100, true, "scale", "[{\"value\":0,\"label\":\"\\u041D\\u0438\\u043A\\u043E\\u0433\\u0430\"},{\"value\":1,\"label\":\"\\u0420\\u044F\\u0434\\u043A\\u043E\"},{\"value\":2,\"label\":\"\\u041F\\u043E\\u043D\\u044F\\u043A\\u043E\\u0433\\u0430\"},{\"value\":3,\"label\":\"\\u041F\\u043E\\u0447\\u0442\\u0438 \\u0432\\u0438\\u043D\\u0430\\u0433\\u0438\"}]", "Колко често се чувстваш самотен(а)?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0011"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "depressive_symptoms", 110, true, "scale", "[{\"value\":0,\"label\":\"\\u041D\\u0438\\u043A\\u043E\\u0433\\u0430\"},{\"value\":1,\"label\":\"\\u0420\\u044F\\u0434\\u043A\\u043E\"},{\"value\":2,\"label\":\"\\u041F\\u043E\\u043D\\u044F\\u043A\\u043E\\u0433\\u0430\"},{\"value\":3,\"label\":\"\\u041F\\u043E\\u0447\\u0442\\u0438 \\u0432\\u0441\\u0435\\u043A\\u0438 \\u0434\\u0435\\u043D\"}]", "Колко често губиш интерес към неща, които са ти носили радост?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0012"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "depressive_symptoms", 120, true, "scale", "[{\"value\":0,\"label\":\"\\u0421\\u043F\\u043E\\u043A\\u043E\\u0439\\u043D\\u043E\"},{\"value\":1,\"label\":\"\\u0421 \\u043B\\u0435\\u043A\\u0438 \\u0437\\u0430\\u0442\\u0440\\u0443\\u0434\\u043D\\u0435\\u043D\\u0438\\u044F\"},{\"value\":2,\"label\":\"\\u041B\\u043E\\u0448\\u043E\"},{\"value\":3,\"label\":\"\\u041F\\u043E\\u0447\\u0442\\u0438 \\u043D\\u0435 \\u0441\\u043F\\u044F\"}]", "Как спиш през последните две седмици?", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.CreateIndex(
                name: "ix_risk_assessment_questions_is_active_display_order",
                table: "risk_assessment_questions",
                columns: new[] { "is_active", "display_order" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "risk_assessment_questions");
        }
    }
}
