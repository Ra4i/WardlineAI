using Microsoft.EntityFrameworkCore;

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
            },
            // 112 is the verified pan-European emergency number and Bulgaria's
            // own national one — it is also what the chat flow's own crisis
            // nodes already tell a user to call (see
            // ai-service/app/data/psychologist_flow.json and parent_flow.json),
            // so this entry makes the crisis-resources screen actually carry
            // the number this app's own copy promises. TODO: a Bulgaria-specific
            // addiction/mental-health helpline (name and number) belongs here
            // too, but none is sourced from an authoritative reference in this
            // codebase or its docs — do not fill this in with a guessed number.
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

        // Names and descriptions are in Bulgarian like the rest of the app's
        // wording — see ScreenLabels, ModeLabels, SettingsLabels and every
        // other user-facing string. These five were originally seeded in
        // English; the badges themselves have not changed, only their wire
        // text — see MigrateBadgeTextToBulgarian for the migration that
        // corrects rows already seeded under the earlier English strings.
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

        // The daily-challenge library — TASK-027. Five templates over two
        // event types is enough that a day's pick of up to three can always
        // avoid repeating at least some of yesterday's — see ChallengeSelection.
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

        // The starting content library — TASK-029. One row per content type,
        // spread across modes so mode-filtering has something real to prove:
        // some rows target one mode, one targets two, and the quiz targets
        // none — an empty TargetModes list means unrestricted, so it must
        // show up for every mode.
        modelBuilder.Entity<EducationalContent>().HasData(
            new EducationalContent
            {
                Id = Guid.Parse("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d01"),
                Title = "Какво е тригер?",
                Slug = "kakvo-e-triger",
                ContentType = EducationalContentType.Video,
                Body = """{"url":"https://example.org/videos/triggers.mp4","durationSeconds":180}""",
                TargetModes = ["problem"],
                Category = "Основи",
                IsPublished = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new EducationalContent
            {
                Id = Guid.Parse("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d02"),
                Title = "Един труден ден",
                Slug = "edin-truden-den",
                ContentType = EducationalContentType.Story,
                Body = """{"paragraphs":["Денят започна спокойно.","После нещо го провокира.","Той спря и потърси помощ, вместо да продължи по стария начин."]}""",
                TargetModes = ["problem"],
                Category = "Възстановяване",
                IsPublished = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new EducationalContent
            {
                Id = Guid.Parse("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d03"),
                Title = "Как да реагираш в криза",
                Slug = "kak-da-reagirash-v-kriza",
                ContentType = EducationalContentType.Simulation,
                Body = """{"steps":[{"prompt":"Забелязваш признаци на криза. Какво правиш първо?","choices":["Питаш спокойно как е","Веднага звъниш на всички"]},{"prompt":"Той не иска да говори. Какво следва?","choices":["Оставяш пространство и оставаш наблизо","Настояваш веднага"]}]}""",
                TargetModes = ["problem", "parent"],
                Category = "Практика",
                IsPublished = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new EducationalContent
            {
                Id = Guid.Parse("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d04"),
                Title = "Провери знанията си",
                Slug = "proveri-znaniyata-si",
                ContentType = EducationalContentType.Quiz,
                Body = """{"questions":[{"prompt":"Кое е първата стъпка при криза?","options":["Изслушване","Игнориране"],"correctIndex":0}]}""",

                // Unrestricted: a basics quiz applies regardless of which
                // mode is asking.
                TargetModes = [],
                Category = "Основи",
                IsPublished = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            },
            new EducationalContent
            {
                Id = Guid.Parse("6b7c8d9e-3f4a-4b5c-9d8e-2f3a4b5c6d05"),
                Title = "Не съм сам(а) в това",
                Slug = "ne-sym-sam-v-tova",
                ContentType = EducationalContentType.Testimonial,
                Body = """{"quote":"Пътят не беше лесен, но не бях сам(а) в него.","author":"Анонимен родител"}""",
                TargetModes = ["parent", "friend"],
                Category = "Истории",
                IsPublished = true,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            });

        // The risk questionnaire's starting bank: two questions for each of the
        // six dimensions the product spec names. Seeded through the migration so
        // a fresh database has a working questionnaire, and editable afterwards
        // with plain SQL — the client holds no copy of any of this.
        //
        // DisplayOrder leaves gaps of ten so a question can be slotted between
        // two others without renumbering the rest.
        modelBuilder.Entity<RiskAssessmentQuestion>().HasData(
            new RiskAssessmentQuestion
            {
                Id = Guid.Parse("3d2c1b0a-4e5f-4a6b-9c8d-7e6f5a4b0001"),
                Dimension = RiskDimension.SubstanceUseFrequency,
                Prompt = "Колко често си употребявал(а) алкохол или други вещества през последния месец?",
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
                Prompt = "Колко често отсъстваш от училище без основателна причина?",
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
                Prompt = "Кое описва най-добре положението ти в училище сега?",
                Kind = QuestionKinds.Choice,
                Options =
                [
                    new QuestionOption(0, "Справям се добре"),
                    new QuestionOption(1, "Имам проблеми с оценките"),
                    new QuestionOption(2, "Имам проблеми с поведението"),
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
                    new QuestionOption(0, "С приятели, които не употребяват алкохол/наркотици"),
                    new QuestionOption(1, "В смесена компания"),
                    new QuestionOption(2, "Сам(а)"),
                    new QuestionOption(3, "С приятели, които употребяват алкохол/наркотици"),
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
