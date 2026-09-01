using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Entities;

namespace WardlineAI.Api.Data;


// Starter reference data applied as part of the migration. Values must stay
// constant: EF Core rejects dynamic values in seed data.
public static class SeedData
{
    private static readonly DateTimeOffset SeededAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CrisisResource>().HasData(
            new CrisisResource
            {
                Id = Guid.Parse("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a01"),
                Name = "988 Suicide & Crisis Lifeline",
                Description = "Free, confidential 24/7 crisis support across the United States.",
                PhoneNumber = "988",
                Url = "https://988lifeline.org",
                Region = "US",
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new CrisisResource
            {
                Id = Guid.Parse("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a02"),
                Name = "Crisis Text Line",
                Description = "24/7 text-based crisis support.",
                PhoneNumber = "741741",
                Url = "https://www.crisistextline.org",
                Region = "US",
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new CrisisResource
            {
                Id = Guid.Parse("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a03"),
                Name = "Samaritans",
                Description = "24/7 confidential emotional support in the UK and Ireland.",
                PhoneNumber = "116123",
                Url = "https://www.samaritans.org",
                Region = "UK",
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new CrisisResource
            {
                Id = Guid.Parse("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a04"),
                Name = "International Association for Suicide Prevention",
                Description = "Directory of crisis centres worldwide.",
                Url = "https://www.iasp.info/resources/Crisis_Centres/",
                Region = "GLOBAL",
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            });

        modelBuilder.Entity<Badge>().HasData(
            new Badge
            {
                Id = Guid.Parse("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e01"),
                Code = "first_journal_entry",
                Name = "First Steps",
                Description = "Wrote your first journal entry.",
                Conditions = """{"journal_entries_count":1}""",
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new Badge
            {
                Id = Guid.Parse("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e02"),
                Code = "seven_day_streak",
                Name = "Week of Reflection",
                Description = "Journaled seven days in a row.",
                Conditions = """{"streak_days":7}""",
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new Badge
            {
                Id = Guid.Parse("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e03"),
                Code = "first_action_plan_completed",
                Name = "Plan in Motion",
                Description = "Completed your first action plan.",
                Conditions = """{"action_plans_completed":1}""",
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new Badge
            {
                Id = Guid.Parse("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e04"),
                Code = "reached_out",
                Name = "Reached Out",
                Description = "Used the SOS feature to get help when it mattered.",
                Conditions = """{"sos_events_count":1}""",
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new Badge
            {
                Id = Guid.Parse("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e05"),
                Code = "trusted_circle",
                Name = "Trusted Circle",
                Description = "Added a trusted contact.",
                Conditions = """{"trusted_contacts_count":1}""",
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            });
    }
}
