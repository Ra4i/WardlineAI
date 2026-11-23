using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    // The school_problems questions now say "училище/работа", so the question
    // bank is not assumed to be a student's. The bank is seeded with HasData, so
    // a wording change needs a migration or EF's pending-model-changes check
    // fails at startup. This updates only questions ...0007 and ...0008 (prompt
    // of both, options of ...0008), by seeded primary key; no other row, and no
    // answer already given, is touched. Option values (0-3) are unchanged, so
    // stored answers and scoring keep their meaning.
    //
    // Reversible: Down restores the previous texts.
    /// <inheritdoc />
    public partial class ClarifySchoolQuestionWording : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "risk_assessment_questions",
                keyColumn: "id",
                keyValue: new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0007"),
                column: "prompt",
                value: "Колко често отсъстваш от училище/работа без основателна причина?");

            migrationBuilder.UpdateData(
                table: "risk_assessment_questions",
                keyColumn: "id",
                keyValue: new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0008"),
                column: "prompt",
                value: "Кое описва най-добре положението ти в училище/работа сега?");

            migrationBuilder.UpdateData(
                table: "risk_assessment_questions",
                keyColumn: "id",
                keyValue: new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0008"),
                column: "options",
                value: "[{\"value\":0,\"label\":\"\\u0421\\u043F\\u0440\\u0430\\u0432\\u044F\\u043C \\u0441\\u0435 \\u0434\\u043E\\u0431\\u0440\\u0435\"},{\"value\":1,\"label\":\"\\u0418\\u043C\\u0430\\u043C \\u043F\\u0440\\u043E\\u0431\\u043B\\u0435\\u043C\\u0438 \\u0441 \\u043A\\u043E\\u043B\\u0435\\u0433\\u0438\\u0442\\u0435/\\u0441\\u044A\\u0443\\u0447\\u0435\\u043D\\u0438\\u0446\\u0438\\u0442\\u0435\"},{\"value\":2,\"label\":\"\\u0418\\u043C\\u0430\\u043C \\u043F\\u0440\\u043E\\u0431\\u043B\\u0435\\u043C\\u0438 \\u0441 \\u043E\\u0442\\u0441\\u044A\\u0441\\u0442\\u0432\\u0438\\u044F\\u0442\\u0430 \\u0438/\\u0438\\u043B\\u0438 \\u0434\\u0438\\u0441\\u0446\\u0438\\u043F\\u043B\\u0438\\u043D\\u0430\\u0442\\u0430\"},{\"value\":3,\"label\":\"\\u041D\\u0435 \\u0445\\u043E\\u0434\\u044F \\u0440\\u0435\\u0434\\u043E\\u0432\\u043D\\u043E\"}]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "risk_assessment_questions",
                keyColumn: "id",
                keyValue: new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0007"),
                column: "prompt",
                value: "Колко често отсъстваш от училище без основателна причина?");

            migrationBuilder.UpdateData(
                table: "risk_assessment_questions",
                keyColumn: "id",
                keyValue: new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0008"),
                column: "prompt",
                value: "Кое описва най-добре положението ти в училище сега?");

            migrationBuilder.UpdateData(
                table: "risk_assessment_questions",
                keyColumn: "id",
                keyValue: new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0008"),
                column: "options",
                value: "[{\"value\":0,\"label\":\"\\u0421\\u043F\\u0440\\u0430\\u0432\\u044F\\u043C \\u0441\\u0435 \\u0434\\u043E\\u0431\\u0440\\u0435\"},{\"value\":1,\"label\":\"\\u0418\\u043C\\u0430\\u043C \\u043F\\u0440\\u043E\\u0431\\u043B\\u0435\\u043C\\u0438 \\u0441 \\u043E\\u0446\\u0435\\u043D\\u043A\\u0438\\u0442\\u0435\"},{\"value\":2,\"label\":\"\\u0418\\u043C\\u0430\\u043C \\u043F\\u0440\\u043E\\u0431\\u043B\\u0435\\u043C\\u0438 \\u0441 \\u043F\\u043E\\u0432\\u0435\\u0434\\u0435\\u043D\\u0438\\u0435\\u0442\\u043E\"},{\"value\":3,\"label\":\"\\u041D\\u0435 \\u0445\\u043E\\u0434\\u044F \\u0440\\u0435\\u0434\\u043E\\u0432\\u043D\\u043E\"}]");
        }
    }
}
