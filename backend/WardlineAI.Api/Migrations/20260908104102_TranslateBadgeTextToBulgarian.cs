using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    /// <inheritdoc />
    public partial class TranslateBadgeTextToBulgarian : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "badges",
                keyColumn: "id",
                keyValue: new Guid("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e01"),
                columns: new[] { "description", "name" },
                values: new object[] { "Написа първия си запис в дневника.", "Първи стъпки" });

            migrationBuilder.UpdateData(
                table: "badges",
                keyColumn: "id",
                keyValue: new Guid("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e02"),
                columns: new[] { "description", "name" },
                values: new object[] { "Води дневник седем дни подред.", "Седмица на размисъл" });

            migrationBuilder.UpdateData(
                table: "badges",
                keyColumn: "id",
                keyValue: new Guid("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e03"),
                columns: new[] { "description", "name" },
                values: new object[] { "Завърши първия си план за действие.", "План в действие" });

            migrationBuilder.UpdateData(
                table: "badges",
                keyColumn: "id",
                keyValue: new Guid("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e04"),
                columns: new[] { "description", "name" },
                values: new object[] { "Използва SOS функцията, за да потърсиш помощ, когато имаше нужда.", "Потърси помощ" });

            migrationBuilder.UpdateData(
                table: "badges",
                keyColumn: "id",
                keyValue: new Guid("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e05"),
                columns: new[] { "description", "name" },
                values: new object[] { "Добави доверен контакт.", "Кръг на доверието" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "badges",
                keyColumn: "id",
                keyValue: new Guid("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e01"),
                columns: new[] { "description", "name" },
                values: new object[] { "Wrote your first journal entry.", "First Steps" });

            migrationBuilder.UpdateData(
                table: "badges",
                keyColumn: "id",
                keyValue: new Guid("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e02"),
                columns: new[] { "description", "name" },
                values: new object[] { "Journaled seven days in a row.", "Week of Reflection" });

            migrationBuilder.UpdateData(
                table: "badges",
                keyColumn: "id",
                keyValue: new Guid("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e03"),
                columns: new[] { "description", "name" },
                values: new object[] { "Completed your first action plan.", "Plan in Motion" });

            migrationBuilder.UpdateData(
                table: "badges",
                keyColumn: "id",
                keyValue: new Guid("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e04"),
                columns: new[] { "description", "name" },
                values: new object[] { "Used the SOS feature to get help when it mattered.", "Reached Out" });

            migrationBuilder.UpdateData(
                table: "badges",
                keyColumn: "id",
                keyValue: new Guid("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e05"),
                columns: new[] { "description", "name" },
                values: new object[] { "Added a trusted contact.", "Trusted Circle" });
        }
    }
}
