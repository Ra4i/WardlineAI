using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WardlineAI.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddBulgariaCrisisResource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "crisis_resources",
                columns: new[] { "id", "created_at", "description", "is_active", "name", "phone_number", "region", "updated_at", "url" },
                values: new object[] { new Guid("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a05"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Безплатен, денонощен номер за спешна помощ в България и навсякъде в ЕС.", true, "112 — Единен европейски номер за спешни повиквания", "112", "BG", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "crisis_resources",
                keyColumn: "id",
                keyValue: new Guid("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a05"));
        }
    }
}
