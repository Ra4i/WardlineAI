using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Data;
using WardlineAI.Api.Services.Diary;
using WardlineAI.Api.Services.Progress;
using ActionPlanEntity = WardlineAI.Api.Entities.ActionPlan.ActionPlan;
using RiskAssessmentEntity = WardlineAI.Api.Entities.RiskAssessment.RiskAssessment;

namespace WardlineAI.Api.Services.Demo;

// A refusal with a message that is safe to print as it is.
public sealed class DemoSeedException(string message) : Exception(message);

public sealed record DemoSeedSummary(
    Guid UserId,
    int RemovedRows,
    string RiskLevel,
    int RiskScore,
    int Tasks,
    int TasksCompleted,
    int DiaryEntries,
    DateOnly FirstDiaryDate,
    DateOnly LastDiaryDate,
    int ProgressSnapshots,
    int Insights,
    int Points,
    int Level,
    int Badges);

// Fills one existing user with fictional demo data through the same services
// the API uses, so encryption, scoring, plan generation, insights, progress and
// points follow the real rules. Run only from the seed-demo command (nothing
// maps it to a route). Everything is relative to "now" so charts end today, and
// every choice comes from a fixed Random seed, so two runs give the same data.
public sealed class DemoDataSeeder(
    WardlineDbContext database,
    ScoringService scoring,
    PlanGeneratorService planGenerator,
    DiaryInsightsService diaryInsights,
    ProgressRollupService progress,
    GamificationService gamification,
    IEncryptionService encryption,
    TimeProvider clock)
{
    public const int DiaryDays = 21;

    private const int RandomSeed = 20260101;

    // The plan started this many days ago, so its week ends today.
    private const int PlanStartedDaysAgo = 5;

    // Which plan days were done; the others stay open (one missed, today's pending).
    private static readonly int[] CompletedPlanDays = [0, 1, 2, 4];

    // The answer each dimension leans towards; the closest offered option is
    // picked, which lands the assessment at a moderate level.
    private static readonly IReadOnlyDictionary<string, int> AnswerTargets =
        new Dictionary<string, int>(StringComparer.Ordinal)
        {
            [RiskDimensions.SubstanceUseFrequency] = 2,
            [RiskDimensions.DepressiveSymptoms] = 1,
            [RiskDimensions.MentalState] = 2,
            [RiskDimensions.FamilyEnvironment] = 1,
            [RiskDimensions.SchoolProblems] = 2,
            [RiskDimensions.SocialContacts] = 1,
        };

    private static readonly IReadOnlyDictionary<DayOfWeek, string[]> Notes =
        new Dictionary<DayOfWeek, string[]>
        {
            [DayOfWeek.Monday] =
            [
                "Понеделник е тежък, имах контролно, но минах спокойно.",
                "Започнах седмицата с кратка разходка преди училище.",
            ],
            [DayOfWeek.Tuesday] =
            [
                "Обикновен ден. Прибрах се, пуснах музика и си отдъхнах.",
                "Свърших домашните рано и имах време за себе си.",
            ],
            [DayOfWeek.Wednesday] =
            [
                "Много задачи за училище, вечерта малко ме стресна.",
                "Днес всичко се натрупа, но си направих списък и се подредих.",
            ],
            [DayOfWeek.Thursday] =
            [
                "Ходих на тренировка. След нея се чувствам много по-добре.",
                "Добър ден — тренировка и вечеря със семейството.",
            ],
            [DayOfWeek.Friday] =
            [
                "Петък вечер пак ме тегли към старата компания, но излязох на разходка.",
                "Петък е най-трудният ден — всички излизат, а аз се опитвам да запълня вечерта.",
                "Звъннаха ми да излизаме, отказах и гледах филм с брат ми.",
            ],
            [DayOfWeek.Saturday] =
            [
                "Станах късно, но денят мина добре.",
                "Помогнах вкъщи, после се видях с приятел на кафе.",
            ],
            [DayOfWeek.Sunday] =
            [
                "Спокойна неделя, подредих стаята и си написах плана за седмицата.",
                "Не правих много, но не се чувствам зле.",
            ],
        };

    public async Task<DemoSeedSummary> SeedAsync(
        Guid? requestedUserId, bool reset, CancellationToken cancellationToken = default)
    {
        var user = await ResolveUserAsync(requestedUserId, cancellationToken);

        var existing = await ExistingRowsAsync(user.Id, cancellationToken);

        if (existing > 0 && !reset)
        {
            throw new DemoSeedException(
                $"That user already has {existing} demo-able rows (assessments, plans, diary entries, "
                + "snapshots, insights, points or badges). Run again with --reset to replace them.");
        }

        var questions = await LoadQuestionsAsync(cancellationToken);

        // All or nothing: a failure part-way leaves the user as it was.
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        var removed = reset ? await DeleteExistingAsync(user.Id, cancellationToken) : 0;

        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        user.Mode = UserMode.Problem;
        user.UpdatedAt = now;

        var assessment = AddAssessment(user.Id, questions, today, now, out var score);
        var plan = AddPlan(assessment, score, today, now);
        var entries = AddDiaryEntries(user.Id, today, now);

        await database.SaveChangesAsync(cancellationToken);

        var completedTasks = plan.Tasks.Count(task => task.IsCompleted);

        // The same awards the controllers make, in one call per kind of event.
        await gamification.AwardPointsAsync(
            user.Id,
            GamificationPointValues.AssessmentCompleted
                + GamificationPointValues.DiaryEntrySaved * entries.Count
                + GamificationPointValues.TaskCompleted * completedTasks,
            cancellationToken);

        await gamification.EvaluateBadgesAsync(user.Id, cancellationToken);

        await diaryInsights.RefreshAsync(user.Id, force: true, cancellationToken);

        for (var offset = DiaryDays - 1; offset >= 0; offset--)
        {
            await progress.RollUpUserDayAsync(user.Id, today.AddDays(-offset), cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return await SummariseAsync(
            user.Id, removed, assessment, plan, completedTasks, entries, cancellationToken);
    }

    private async Task<User> ResolveUserAsync(Guid? requestedUserId, CancellationToken cancellationToken)
    {
        if (requestedUserId is { } id)
        {
            return await database.Users
                .FirstOrDefaultAsync(row => row.Id == id && row.DeletedAt == null, cancellationToken)
                ?? throw new DemoSeedException("No user with that id exists (or it was deleted).");
        }

        var recent = await database.Users
            .Where(row => row.DeletedAt == null)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Take(6)
            .ToListAsync(cancellationToken);

        if (recent.Count == 0)
        {
            throw new DemoSeedException(
                "There is no user yet. Launch the app once so it creates its anonymous user, then run this again.");
        }

        if (recent.Count > 1)
        {
            throw new DemoSeedException(
                "More than one user exists, so the target is ambiguous. Pass --user-id <guid>. "
                + "Most recently created first: "
                + string.Join(", ", recent.Take(5).Select(row => $"{row.Id} ({row.CreatedAt:yyyy-MM-dd HH:mm} UTC)"))
                + ".");
        }

        return recent[0];
    }

    private async Task<int> ExistingRowsAsync(Guid userId, CancellationToken cancellationToken) =>
        await database.RiskAssessments.CountAsync(row => row.UserId == userId, cancellationToken)
        + await database.ActionPlans.CountAsync(row => row.UserId == userId, cancellationToken)
        + await database.JournalEntries.CountAsync(row => row.UserId == userId, cancellationToken)
        + await database.ProgressSnapshots.CountAsync(row => row.UserId == userId, cancellationToken)
        + await database.DiaryInsights.CountAsync(row => row.UserId == userId, cancellationToken)
        + await database.RiskPredictions.CountAsync(row => row.UserId == userId, cancellationToken)
        + await database.UserBadges.CountAsync(row => row.UserId == userId, cancellationToken)
        + await database.UserPoints.CountAsync(row => row.UserId == userId, cancellationToken);

    // Children before parents: tasks, plans, then the assessments the plans point at.
    private async Task<int> DeleteExistingAsync(Guid userId, CancellationToken cancellationToken) =>
        await database.ActionPlanTasks.Where(row => row.ActionPlan.UserId == userId).ExecuteDeleteAsync(cancellationToken)
        + await database.ActionPlans.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken)
        + await database.RiskAssessments.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken)
        + await database.JournalEntries.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken)
        + await database.ProgressSnapshots.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken)
        + await database.DiaryInsights.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken)
        + await database.RiskPredictions.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken)
        + await database.UserBadges.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken)
        + await database.UserPoints.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken);

    private async Task<List<RiskAssessmentQuestion>> LoadQuestionsAsync(CancellationToken cancellationToken)
    {
        var questions = (await database.RiskAssessmentQuestions
                .Where(question => question.IsActive)
                .OrderBy(question => question.DisplayOrder)
                .ThenBy(question => question.Id)
                .ToListAsync(cancellationToken))
            .Where(question => question.Options.Count > 0)
            .ToList();

        return questions.Count > 0
            ? questions
            : throw new DemoSeedException(
                "The questionnaire has no active questions. Has the database been migrated?");
    }

    private RiskAssessmentEntity AddAssessment(
        Guid userId,
        List<RiskAssessmentQuestion> questions,
        DateOnly today,
        DateTimeOffset now,
        out RiskScoreResult score)
    {
        var answers = questions
            .Select(question =>
            {
                var dimension = RiskDimensions.ToWire(question.Dimension);
                var target = AnswerTargets.GetValueOrDefault(dimension, 1);

                var option = question.Options
                    .OrderBy(candidate => Math.Abs(candidate.Value - target))
                    .ThenBy(candidate => candidate.Value)
                    .First();

                return new StoredAnswer(question.Id.ToString(), dimension, option.Value, option.Label);
            })
            .ToList();

        score = scoring.Score(answers);

        var assessedAt = At(today.AddDays(-PlanStartedDaysAgo), 17, 10, now);

        var assessment = new RiskAssessmentEntity
        {
            UserId = userId,
            RiskLevel = score.Level,
            Score = score.Score,
            Answers = new AssessmentAnswers { Answers = answers }.ToJson(),
            AssessedAt = assessedAt,
            CreatedAt = assessedAt,
            UpdatedAt = assessedAt,
        };

        database.RiskAssessments.Add(assessment);

        return assessment;
    }

    private ActionPlanEntity AddPlan(
        RiskAssessmentEntity assessment, RiskScoreResult score, DateOnly today, DateTimeOffset now)
    {
        var generated = planGenerator.Generate(score.Level, UserMode.Problem, score.Breakdown);

        var planStart = today.AddDays(-PlanStartedDaysAgo);
        var createdAt = At(planStart, 17, 12, now);

        var plan = new ActionPlanEntity
        {
            RiskAssessment = assessment,
            UserId = assessment.UserId,
            Title = generated.Title,
            Status = ActionPlanStatuses.Active,
            Structure = JsonSerializer.Serialize(generated),
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
            Tasks =
            [
                .. generated.Tasks.Select(task =>
                {
                    var due = planStart.AddDays(task.DayOffset);
                    var done = CompletedPlanDays.Contains(task.DayOffset);
                    DateTimeOffset? completedAt = done ? At(due, 18, 40, now) : null;

                    return new ActionPlanTask
                    {
                        Title = task.Title,
                        Description = task.Description,
                        TemplateId = task.TemplateId,
                        Tag = task.Tag,
                        IsCompleted = done,
                        DueDate = due,
                        CompletedAt = completedAt,
                        CreatedAt = createdAt,
                        UpdatedAt = completedAt ?? createdAt,
                    };
                }),
            ],
        };

        database.ActionPlans.Add(plan);

        return plan;
    }

    // Cravings spike on Fridays (the weekday pattern the insights find), mood
    // climbs slowly, stress shows up on Mondays and Wednesdays.
    private List<JournalEntry> AddDiaryEntries(Guid userId, DateOnly today, DateTimeOffset now)
    {
        var random = new Random(RandomSeed);
        var entries = new List<JournalEntry>(DiaryDays);

        for (var index = 0; index < DiaryDays; index++)
        {
            var date = today.AddDays(index - (DiaryDays - 1));
            var day = date.DayOfWeek;
            var friday = day == DayOfWeek.Friday;

            // Every draw is made on every pass, so the sequence never depends on the branch.
            var moodNoise = random.NextDouble() - 0.5;
            var cravingDraw = random.Next(0, 2);
            var cravingOther = random.Next(1, 5);
            var skipNote = random.NextDouble() < 0.15;
            var notePick = random.Next();
            var lonely = random.NextDouble() < 0.7;
            var minute = random.Next(0, 40);

            var mood = 2.5 + 1.5 * index / (DiaryDays - 1) + moodNoise - (friday ? 0.8 : 0.0);

            var craving = day switch
            {
                DayOfWeek.Friday => 7 + cravingDraw,
                DayOfWeek.Saturday => 4 + cravingDraw,
                _ => cravingOther,
            };

            var notes = Notes[day];
            var note = skipNote && !friday ? null : notes[notePick % notes.Length];

            var entry = new JournalEntry
            {
                UserId = userId,
                EntryDate = date,
                Mood = Math.Clamp((int)Math.Round(mood, MidpointRounding.AwayFromZero), DiaryScales.MoodMin, DiaryScales.MoodMax),
                Craving = craving,
                UsedToday = false,
                EncryptedTriggers = DiaryTagsEncryption.Encrypt(encryption, DiaryTags.From(Triggers(day, lonely))),
                EncryptedWhatHelped = DiaryTagsEncryption.Encrypt(encryption, DiaryTags.From(WhatHelped(day))),
                EncryptedNote = note is null ? null : encryption.Encrypt(note),
                CreatedAt = At(date, friday ? 20 : 18, minute, now),
            };

            entry.UpdatedAt = entry.CreatedAt;
            entries.Add(entry);
        }

        database.JournalEntries.AddRange(entries);

        return entries;
    }

    private static string[] Triggers(DayOfWeek day, bool lonely) => day switch
    {
        DayOfWeek.Monday or DayOfWeek.Wednesday => ["стрес"],
        DayOfWeek.Friday => ["компания", "скука"],
        DayOfWeek.Saturday => ["компания"],
        DayOfWeek.Sunday when lonely => ["самота"],
        _ => [],
    };

    private static string[] WhatHelped(DayOfWeek day) => day switch
    {
        DayOfWeek.Thursday => ["спорт"],
        DayOfWeek.Friday => ["разходка", "разговор с приятел"],
        DayOfWeek.Saturday => ["разходка"],
        _ => [],
    };

    private async Task<DemoSeedSummary> SummariseAsync(
        Guid userId,
        int removed,
        RiskAssessmentEntity assessment,
        ActionPlanEntity plan,
        int completedTasks,
        List<JournalEntry> entries,
        CancellationToken cancellationToken)
    {
        var points = await database.UserPoints
            .AsNoTracking()
            .FirstAsync(row => row.UserId == userId, cancellationToken);

        var insights = await diaryInsights.CurrentAsync(userId, cancellationToken);

        return new DemoSeedSummary(
            userId,
            removed,
            assessment.RiskLevel,
            assessment.Score ?? 0,
            plan.Tasks.Count,
            completedTasks,
            entries.Count,
            entries.Min(entry => entry.EntryDate),
            entries.Max(entry => entry.EntryDate),
            await database.ProgressSnapshots.CountAsync(row => row.UserId == userId, cancellationToken),
            insights?.Insights.Insights.Count ?? 0,
            points.TotalPoints,
            points.Level,
            await database.UserBadges.CountAsync(row => row.UserId == userId, cancellationToken));
    }

    // A time of day on a date, never later than now.
    private static DateTimeOffset At(DateOnly date, int hour, int minute, DateTimeOffset now)
    {
        var planned = new DateTimeOffset(date.ToDateTime(new TimeOnly(hour, minute)), TimeSpan.Zero);

        return planned > now ? now : planned;
    }
}
