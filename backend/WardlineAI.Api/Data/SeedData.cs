using Microsoft.EntityFrameworkCore;

namespace WardlineAI.Api.Data;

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
                IsActive = false,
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
                IsActive = false,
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
                IsActive = false,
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
                IsActive = false,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new CrisisResource
            {
                Id = Guid.Parse("2f1a6b1e-0d1f-4c9a-9a3e-1b1f0c5d7a05"),
                Name = "112 — Единен европейски номер за спешни повиквания",
                Description = "Безплатен, денонощен номер за спешна помощ в България и навсякъде в ЕС.",
                PhoneNumber = "112",
                Region = "BG",
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            });

        modelBuilder.Entity<Badge>().HasData(
            new Badge
            {
                Id = Guid.Parse("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e01"),
                Code = "first_journal_entry",
                Name = "Първи стъпки",
                Description = "Написа първия си запис в дневника.",
                Conditions = """{"journal_entries_count":1}""",
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new Badge
            {
                Id = Guid.Parse("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e02"),
                Code = "seven_day_streak",
                Name = "Седмица на размисъл",
                Description = "Води дневник седем дни подред.",
                Conditions = """{"streak_days":7}""",
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new Badge
            {
                Id = Guid.Parse("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e03"),
                Code = "first_action_plan_completed",
                Name = "План в действие",
                Description = "Завърши първия си план за действие.",
                Conditions = """{"action_plans_completed":1}""",
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new Badge
            {
                Id = Guid.Parse("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e04"),
                Code = "reached_out",
                Name = "Потърси помощ",
                Description = "Използва SOS функцията, за да потърсиш помощ, когато имаше нужда.",
                Conditions = """{"sos_events_count":1}""",
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new Badge
            {
                Id = Guid.Parse("8c4d5e6f-1a2b-4c3d-8e9f-0a1b2c3d4e05"),
                Code = "trusted_circle",
                Name = "Кръг на доверието",
                Description = "Добави доверен контакт.",
                Conditions = """{"trusted_contacts_count":1}""",
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            });

        modelBuilder.Entity<ChallengeTemplate>().HasData(
            new ChallengeTemplate
            {
                Id = Guid.Parse("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c01"),
                Code = "log_mood_today",
                Title = "Отбележи настроението си днес",
                Description = "Направи един запис в дневника днес.",
                CompletionEvent = ChallengeEventType.DiaryEntryLogged,
                RequiredCount = 1,
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new ChallengeTemplate
            {
                Id = Guid.Parse("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c02"),
                Code = "complete_one_task_today",
                Title = "Направи една малка стъпка",
                Description = "Отметни поне една задача от плана си днес.",
                CompletionEvent = ChallengeEventType.ActionPlanTaskCompleted,
                RequiredCount = 1,
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new ChallengeTemplate
            {
                Id = Guid.Parse("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c03"),
                Code = "complete_two_tasks_today",
                Title = "Завърши 2 стъпки от плана",
                Description = "Отметни две задачи от плана си днес.",
                CompletionEvent = ChallengeEventType.ActionPlanTaskCompleted,
                RequiredCount = 2,
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new ChallengeTemplate
            {
                Id = Guid.Parse("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c04"),
                Code = "reflect_in_diary",
                Title = "Отдели момент за размисъл",
                Description = "Запиши какво ти помогна днес в дневника.",
                CompletionEvent = ChallengeEventType.DiaryEntryLogged,
                RequiredCount = 1,
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new ChallengeTemplate
            {
                Id = Guid.Parse("5a6b7c8d-2e3f-4a5b-9c8d-1e2f3a4b5c05"),
                Code = "check_in_twice",
                Title = "Провери се сутрин и вечер",
                Description = "Направи два записа в дневника днес.",
                CompletionEvent = ChallengeEventType.DiaryEntryLogged,
                RequiredCount = 2,
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            });

        modelBuilder.Entity<RiskAssessmentQuestion>().HasData(
            new RiskAssessmentQuestion
            {
                Id = Guid.Parse("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0001"),
                Dimension = RiskDimension.SubstanceUseFrequency,
                Prompt = "Колко често си употребявал(а) наркотици през последния месец?",
                Kind = QuestionKinds.Scale,
                Options =
                [
                    new QuestionOption(0, "Никога"),
                    new QuestionOption(1, "Веднъж или два пъти"),
                    new QuestionOption(2, "Няколко пъти месечно"),
                    new QuestionOption(3, "Седмично или по-често"),
                ],
                DisplayOrder = 10,
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new RiskAssessmentQuestion
            {
                Id = Guid.Parse("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0002"),
                Dimension = RiskDimension.SubstanceUseFrequency,
                Prompt = "Случвало ли се е да употребиш повече, отколкото си възнамерявал(а)?",
                Kind = QuestionKinds.Scale,
                Options =
                [
                    new QuestionOption(0, "Никога"),
                    new QuestionOption(1, "Рядко"),
                    new QuestionOption(2, "Понякога"),
                    new QuestionOption(3, "Често"),
                ],
                DisplayOrder = 20,
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new RiskAssessmentQuestion
            {
                Id = Guid.Parse("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0003"),
                Dimension = RiskDimension.MentalState,
                Prompt = "Как би описал(а) настроението си през последните две седмици?",
                Kind = QuestionKinds.Scale,
                Options =
                [
                    new QuestionOption(0, "Спокойно"),
                    new QuestionOption(1, "По-скоро добро"),
                    new QuestionOption(2, "Променливо"),
                    new QuestionOption(3, "Тежко"),
                ],
                DisplayOrder = 30,
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new RiskAssessmentQuestion
            {
                Id = Guid.Parse("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0004"),
                Dimension = RiskDimension.MentalState,
                Prompt = "Колко често се чувстваш тревожен(а) или напрегнат(а)?",
                Kind = QuestionKinds.Scale,
                Options =
                [
                    new QuestionOption(0, "Никога"),
                    new QuestionOption(1, "Рядко"),
                    new QuestionOption(2, "Понякога"),
                    new QuestionOption(3, "Почти всеки ден"),
                ],
                DisplayOrder = 40,
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new RiskAssessmentQuestion
            {
                Id = Guid.Parse("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0005"),
                Dimension = RiskDimension.FamilyEnvironment,
                Prompt = "Колко често има напрежение или конфликти вкъщи?",
                Kind = QuestionKinds.Scale,
                Options =
                [
                    new QuestionOption(0, "Никога"),
                    new QuestionOption(1, "Рядко"),
                    new QuestionOption(2, "Понякога"),
                    new QuestionOption(3, "Често"),
                ],
                DisplayOrder = 50,
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new RiskAssessmentQuestion
            {
                Id = Guid.Parse("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0006"),
                Dimension = RiskDimension.FamilyEnvironment,
                Prompt = "Имаш ли възрастен вкъщи, на когото можеш да разчиташ?",
                Kind = QuestionKinds.Scale,
                Options =
                [
                    new QuestionOption(0, "Да, винаги"),
                    new QuestionOption(1, "Да, обикновено"),
                    new QuestionOption(2, "Рядко"),
                    new QuestionOption(3, "Не"),
                ],
                DisplayOrder = 60,
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new RiskAssessmentQuestion
            {
                Id = Guid.Parse("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0007"),
                Dimension = RiskDimension.SchoolProblems,
                Prompt = "Колко често отсъстваш от училище/работа без основателна причина?",
                Kind = QuestionKinds.Scale,
                Options =
                [
                    new QuestionOption(0, "Никога"),
                    new QuestionOption(1, "Рядко"),
                    new QuestionOption(2, "Понякога"),
                    new QuestionOption(3, "Често"),
                ],
                DisplayOrder = 70,
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new RiskAssessmentQuestion
            {
                Id = Guid.Parse("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0008"),
                Dimension = RiskDimension.SchoolProblems,
                Prompt = "Кое описва най-добре положението ти в училище/работа сега?",
                Kind = QuestionKinds.Choice,
                Options =
                [
                    new QuestionOption(0, "Справям се добре"),
                    new QuestionOption(1, "Имам проблеми с колегите/съучениците"),
                    new QuestionOption(2, "Имам проблеми с отсъствията и/или дисциплината"),
                    new QuestionOption(3, "Не ходя редовно"),
                ],
                DisplayOrder = 80,
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new RiskAssessmentQuestion
            {
                Id = Guid.Parse("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0009"),
                Dimension = RiskDimension.SocialContacts,
                Prompt = "С кого прекарваш най-много от свободното си време?",
                Kind = QuestionKinds.Choice,
                Options =
                [
                    new QuestionOption(0, "С приятели, които не употребяват наркотици"),
                    new QuestionOption(1, "В смесена компания"),
                    new QuestionOption(2, "Сам(а)"),
                    new QuestionOption(3, "С приятели, които употребяват наркотици"),
                ],
                DisplayOrder = 90,
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new RiskAssessmentQuestion
            {
                Id = Guid.Parse("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0010"),
                Dimension = RiskDimension.SocialContacts,
                Prompt = "Колко често се чувстваш самотен(а)?",
                Kind = QuestionKinds.Scale,
                Options =
                [
                    new QuestionOption(0, "Никога"),
                    new QuestionOption(1, "Рядко"),
                    new QuestionOption(2, "Понякога"),
                    new QuestionOption(3, "Почти винаги"),
                ],
                DisplayOrder = 100,
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new RiskAssessmentQuestion
            {
                Id = Guid.Parse("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0011"),
                Dimension = RiskDimension.DepressiveSymptoms,
                Prompt = "Колко често губиш интерес към неща, които са ти носили радост?",
                Kind = QuestionKinds.Scale,
                Options =
                [
                    new QuestionOption(0, "Никога"),
                    new QuestionOption(1, "Рядко"),
                    new QuestionOption(2, "Понякога"),
                    new QuestionOption(3, "Почти всеки ден"),
                ],
                DisplayOrder = 110,
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new RiskAssessmentQuestion
            {
                Id = Guid.Parse("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0012"),
                Dimension = RiskDimension.DepressiveSymptoms,
                Prompt = "Как спиш през последните две седмици?",
                Kind = QuestionKinds.Scale,
                Options =
                [
                    new QuestionOption(0, "Спокойно"),
                    new QuestionOption(1, "С леки затруднения"),
                    new QuestionOption(2, "Лошо"),
                    new QuestionOption(3, "Почти не спя"),
                ],
                DisplayOrder = 120,
                IsActive = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            });
    }
}
