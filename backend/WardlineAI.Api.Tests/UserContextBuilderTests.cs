using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using WardlineAI.Api.Services.Chat;
using static WardlineAI.Api.Tests.ChatHubHarness;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class UserContextBuilderTests(PostgresFixture fixture)
{
    private const string Note = "МОЯТА ЛИЧНА БЕЛЕЖКА ЗА ДЕНЯ";
    private const string TypedTrigger = "онзи тип от квартала";
    private const string TypedHelped = "баба Мария";

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task A_fresh_user_gets_every_field_null_and_nothing_throws()
    {
        using var factory = CreateFactory();
        var userId = await CreateUserAsync(mode: null);

        var context = await BuildAsync(factory, userId, mode: null);

        Assert.Equal(new UserContext(Mode: null), context);
    }

    [Fact]
    public async Task A_seeded_user_gets_every_field_from_their_own_data()
    {
        using var factory = CreateFactory();
        var userId = await CreateUserAsync(UserMode.Problem);
        await SeedAsync(factory, userId);

        var context = await BuildAsync(factory, userId, UserMode.Problem);

        Assert.Equal("problem", context.Mode);
        Assert.Equal(RiskLevels.Moderate, context.RiskLevel);
        Assert.Equal(["Разходка 20 минути", "Пиши на приятел"], context.PendingTasksToday);

        var week = Assert.IsType<DiaryWeekContext>(context.DiaryWeek);
        Assert.Equal(3, week.Entries);
        Assert.Equal(3.0, week.AverageMood);
        Assert.Equal(5.0, week.AverageCraving);
        Assert.Equal(1, week.DaysUsed);
        Assert.Equal(["стрес", "скука"], week.TopTriggers);

        Assert.Equal(["«стрес» се появява в 3 от 3 записа."], context.Insights);
        Assert.Equal([EmotionTags.Sad, EmotionTags.Neutral, EmotionTags.Hopeful], context.EmotionTrend);
        Assert.Equal(2, context.StreakDays);
        Assert.Equal(RiskPredictionCategories.ElevatedRisk, context.RiskPrediction);
    }

    [Theory]
    [InlineData(UserMode.Parent, "parent")]
    [InlineData(UserMode.Friend, "friend")]
    public async Task A_parent_or_friend_gets_the_mode_and_nothing_about_the_person_at_risk(UserMode mode, string wire)
    {
        using var factory = CreateFactory();
        var userId = await CreateUserAsync(mode);
        await SeedAsync(factory, userId);

        var context = await BuildAsync(factory, userId, mode);

        Assert.Equal(new UserContext(Mode: wire), context);
    }

    [Fact]
    public async Task No_diary_free_text_or_typed_tag_reaches_the_chat_payload()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral").ThenChatting(FakeAiService.Chatting("Добре."));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await SetModeAsync(factory, token, "problem");
        await SeedAsync(factory, userId);
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, "Как се справям тази седмица?");

        var payload = ai.ChatRequests[^1];
        var context = ai.LastChatRequest().GetProperty("context");

        Assert.DoesNotContain(Note, payload);
        Assert.DoesNotContain(TypedTrigger, payload);
        Assert.DoesNotContain(TypedHelped, payload);
        Assert.Contains("стрес", context.GetProperty("diaryWeek").GetProperty("topTriggers").EnumerateArray().Select(t => t.GetString()));
        Assert.Equal("moderate", context.GetProperty("riskLevel").GetString());
    }

    [Fact]
    public async Task A_parent_chat_payload_carries_only_the_mode()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral").ThenChatting(FakeAiService.Chatting("Добре."));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await SeedAsync(factory, userId);
        await SetModeAsync(factory, token, "parent");
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, "Синът ми се прибира късно");

        var context = ai.LastChatRequest().GetProperty("context");
        var present = context.EnumerateObject()
            .Where(field => field.Value.ValueKind != JsonValueKind.Null)
            .Select(field => field.Name);

        Assert.Equal(["mode"], present);
        Assert.Equal("parent", context.GetProperty("mode").GetString());
    }

    private WardlineApiFactory CreateFactory(FakeAiService? ai = null) =>
        new(connectionString: fixture.ConnectionString, aiHandler: ai);

    private static async Task<UserContext> BuildAsync(WardlineApiFactory factory, Guid userId, UserMode? mode)
    {
        using var scope = factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<UserContextBuilder>()
            .BuildAsync(userId, mode, CancellationToken.None);
    }

    private async Task<Guid> CreateUserAsync(UserMode? mode)
    {
        await using var context = fixture.CreateContext();

        var user = new User { Mode = mode };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        return user.Id;
    }

    // One of everything the context draws on, plus things it must never pass
    // on: a diary note, typed tags, an insight quoting a typed tag, a task that
    // is done, a task due tomorrow, and a superseded assessment.
    private async Task SeedAsync(WardlineApiFactory factory, Guid userId)
    {
        var encryption = factory.Services.GetRequiredService<IEncryptionService>();
        var now = DateTimeOffset.UtcNow;

        await using var context = fixture.CreateContext();

        context.RiskAssessments.Add(new RiskAssessment
        {
            UserId = userId, RiskLevel = RiskLevels.High, Score = 70, AssessedAt = now.AddDays(-30),
        });

        var assessment = new RiskAssessment
        {
            UserId = userId,
            RiskLevel = RiskLevels.Moderate,
            Score = 45,
            Answers = """{"substance_use_frequency": 3}""",
            AssessedAt = now.AddDays(-5),
        };
        context.RiskAssessments.Add(assessment);

        var plan = new ActionPlan
        {
            UserId = userId, RiskAssessment = assessment, Title = "План", Status = ActionPlanStatuses.Active,
        };
        plan.Tasks.Add(new ActionPlanTask { Title = "Разходка 20 минути", DueDate = Today, CreatedAt = now.AddMinutes(-3) });
        plan.Tasks.Add(new ActionPlanTask { Title = "Пиши на приятел", DueDate = Today, CreatedAt = now.AddMinutes(-2) });
        plan.Tasks.Add(new ActionPlanTask { Title = "Вече направено", DueDate = Today, IsCompleted = true, CreatedAt = now.AddMinutes(-1) });
        plan.Tasks.Add(new ActionPlanTask { Title = "Утрешна задача", DueDate = Today.AddDays(1), CreatedAt = now });
        context.ActionPlans.Add(plan);

        context.JournalEntries.AddRange(
            Entry(0, mood: 4, craving: 3, used: false, ["стрес", TypedTrigger]),
            Entry(1, mood: 2, craving: 7, used: true, ["стрес", "скука"]),
            Entry(2, mood: 3, craving: 5, used: false, ["Стрес"]),
            // Outside the 7-day window: must not count.
            Entry(10, mood: 1, craving: 10, used: true, ["самота"]));

        context.DiaryInsights.Add(new DiaryInsights
        {
            UserId = userId,
            Status = DiaryInsightStatuses.Ok,
            EntryCount = 3,
            MinimumEntries = 3,
            GeneratedAt = now,
            Insights = DiaryInsightSet.From(
            [
                new DiaryInsight("trigger_frequency", "«стрес» се появява в 3 от 3 записа.", "Планирай почивка."),
                new DiaryInsight("helped", $"«{TypedHelped}» ти е помагало 2 пъти.", "Продължавай."),
            ]),
        });

        var conversation = new Conversation { UserId = userId, Mode = UserMode.Problem, StartedAt = now };
        context.Conversations.Add(conversation);
        context.Messages.AddRange(
            new Message { Conversation = conversation, Role = MessageRoles.User, Content = "а", EmotionTag = EmotionTags.Sad, CreatedAt = now.AddMinutes(-3) },
            new Message { Conversation = conversation, Role = MessageRoles.Assistant, Content = "б", CreatedAt = now.AddMinutes(-2) },
            new Message { Conversation = conversation, Role = MessageRoles.User, Content = "в", EmotionTag = EmotionTags.Neutral, CreatedAt = now.AddMinutes(-1) },
            new Message { Conversation = conversation, Role = MessageRoles.User, Content = "г", EmotionTag = EmotionTags.Hopeful, CreatedAt = now });

        // Clean yesterday and the day before, used three days ago: a streak of 2.
        context.ProgressSnapshots.AddRange(
            new ProgressSnapshot { UserId = userId, SnapshotDate = Today.AddDays(-1), UsedToday = false },
            new ProgressSnapshot { UserId = userId, SnapshotDate = Today.AddDays(-2), UsedToday = false },
            new ProgressSnapshot { UserId = userId, SnapshotDate = Today.AddDays(-3), UsedToday = true });

        context.RiskPredictions.Add(new RiskPredictions
        {
            UserId = userId,
            Status = RiskPredictionStatuses.Ok,
            DaysProvided = 21,
            MinimumDays = 14,
            Prediction = RiskPredictionCategories.ElevatedRisk,
            Confidence = 0.7,
            Strategy = "Довърши една малка задача.",
            GeneratedAt = now,
        });

        await context.SaveChangesAsync();

        JournalEntry Entry(int daysAgo, int mood, int craving, bool used, string[] triggers) => new()
        {
            UserId = userId,
            EntryDate = Today.AddDays(-daysAgo),
            Mood = mood,
            Craving = craving,
            UsedToday = used,
            EncryptedTriggers = DiaryTagsEncryption.Encrypt(encryption, DiaryTags.From(triggers)),
            EncryptedWhatHelped = DiaryTagsEncryption.Encrypt(encryption, DiaryTags.From(["разходка", TypedHelped])),
            EncryptedNote = encryption.Encrypt(Note),
        };
    }
}
