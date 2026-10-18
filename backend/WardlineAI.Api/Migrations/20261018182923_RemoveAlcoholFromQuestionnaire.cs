using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    // The app now covers drugs only, so two seeded questions drop alcohol from
    // their wording. Ids, dimensions and option values are unchanged, so scoring
    // is unaffected; stored assessments keep the labels they were answered with.
    /// <inheritdoc />
    public partial class RemoveAlcoholFromQuestionnaire : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "risk_assessment_questions",
                keyColumn: "id",
                keyValue: new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0001"),
                column: "prompt",
                value: "Колко често си употребявал(а) наркотици през последния месец?");

            migrationBuilder.UpdateData(
                table: "risk_assessment_questions",
                keyColumn: "id",
                keyValue: new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0009"),
                column: "options",
                value: "[{\"value\":0,\"label\":\"\\u0421 \\u043F\\u0440\\u0438\\u044F\\u0442\\u0435\\u043B\\u0438, \\u043A\\u043E\\u0438\\u0442\\u043E \\u043D\\u0435 \\u0443\\u043F\\u043E\\u0442\\u0440\\u0435\\u0431\\u044F\\u0432\\u0430\\u0442 \\u043D\\u0430\\u0440\\u043A\\u043E\\u0442\\u0438\\u0446\\u0438\"},{\"value\":1,\"label\":\"\\u0412 \\u0441\\u043C\\u0435\\u0441\\u0435\\u043D\\u0430 \\u043A\\u043E\\u043C\\u043F\\u0430\\u043D\\u0438\\u044F\"},{\"value\":2,\"label\":\"\\u0421\\u0430\\u043C(\\u0430)\"},{\"value\":3,\"label\":\"\\u0421 \\u043F\\u0440\\u0438\\u044F\\u0442\\u0435\\u043B\\u0438, \\u043A\\u043E\\u0438\\u0442\\u043E \\u0443\\u043F\\u043E\\u0442\\u0440\\u0435\\u0431\\u044F\\u0432\\u0430\\u0442 \\u043D\\u0430\\u0440\\u043A\\u043E\\u0442\\u0438\\u0446\\u0438\"}]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "risk_assessment_questions",
                keyColumn: "id",
                keyValue: new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0001"),
                column: "prompt",
                value: "Колко често си употребявал(а) алкохол или други вещества през последния месец?");

            migrationBuilder.UpdateData(
                table: "risk_assessment_questions",
                keyColumn: "id",
                keyValue: new Guid("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0009"),
                column: "options",
                value: "[{\"value\":0,\"label\":\"\\u0421 \\u043F\\u0440\\u0438\\u044F\\u0442\\u0435\\u043B\\u0438, \\u043A\\u043E\\u0438\\u0442\\u043E \\u043D\\u0435 \\u0443\\u043F\\u043E\\u0442\\u0440\\u0435\\u0431\\u044F\\u0432\\u0430\\u0442 \\u0430\\u043B\\u043A\\u043E\\u0445\\u043E\\u043B/\\u043D\\u0430\\u0440\\u043A\\u043E\\u0442\\u0438\\u0446\\u0438\"},{\"value\":1,\"label\":\"\\u0412 \\u0441\\u043C\\u0435\\u0441\\u0435\\u043D\\u0430 \\u043A\\u043E\\u043C\\u043F\\u0430\\u043D\\u0438\\u044F\"},{\"value\":2,\"label\":\"\\u0421\\u0430\\u043C(\\u0430)\"},{\"value\":3,\"label\":\"\\u0421 \\u043F\\u0440\\u0438\\u044F\\u0442\\u0435\\u043B\\u0438, \\u043A\\u043E\\u0438\\u0442\\u043E \\u0443\\u043F\\u043E\\u0442\\u0440\\u0435\\u0431\\u044F\\u0432\\u0430\\u0442 \\u0430\\u043B\\u043A\\u043E\\u0445\\u043E\\u043B/\\u043D\\u0430\\u0440\\u043A\\u043E\\u0442\\u0438\\u0446\\u0438\"}]");
        }
    }
}
