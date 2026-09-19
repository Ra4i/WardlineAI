using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WardlineAI.Api.Contracts.Chat;
using WardlineAI.Api.Services.RiskPrediction;

namespace WardlineAI.Api.Tests;

// TASK-021's backend half: the nightly sweep that gathers a person's diary,
// chat and task history, calls POST /predict-risk, and stores the answer, and
// GET /risk-predictions that surfaces it.
//
// What a given bundle of history yields is the AI service's decision, proved
// against synthetic multi-week datasets in its own pytest suite
// (test_risk_prediction.py). Nothing here re-tests that correlation math.
// What is tested here is everything this backend owns: that a fresh account
// is told there is not enough data rather than shown a guess, that a
// forecast is stored and superseded rather than accumulated, that the three
// signal sources are actually gathered and forwarded in the lean shape the
// AI service expects, that forecasting never runs inline with a live chat
// turn or a diary save, and that a failure over there leaves the last good
// forecast on someone's screen.
//
// The nightly sweep is driven directly rather than by waiting for the
// configured hour — the same arrangement DiaryInsightsEndpointTests and
// ProgressRollupTests both use.
[Collection(nameof(PostgresCollection))]
public class RiskPredictionsEndpointTests(PostgresFixture fixture)
{
    // ---- A fresh account -----------------------------------------------------

    // The task's verification case. Someone who has just installed the app
    // has no diary to forecast from, and must be told exactly that.
    [Fact]
    public async Task A_fresh_account_is_told_there_is_not_enough_data()
    {
        using var factory = CreateFactory();
        var (client, _, _) = await SignedInAsync(factory);

        var predictions = await PredictionsAsync(client);

        Assert.Equal(RiskPredictionStatuses.NotEnoughData, predictions.Status);
        Assert.Empty(predictions.Predictions);
        Assert.Equal(0, predictions.EntryCount);
        Assert.Null(predictions.GeneratedAt);
    }

    // 200, never 404 — the same reasoning DiaryInsightsController documents.
    [Fact]
    public async Task Predictions_are_always_a_200_even_with_nothing_to_show()
    {
        using var factory = CreateFactory();
        var (client, _, _) = await SignedInAsync(factory);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/risk-predictions")).StatusCode);
    }

    // Reading predictions must not invent a row for someone with no diary, or
    // every dormant account would carry one.
    [Fact]
    public async Task Reading_predictions_stores_nothing_for_an_empty_diary()
    {
        using var factory = CreateFactory();
        var (client, _, userId) = await SignedInAsync(factory);

        await PredictionsAsync(client);
        await RefreshAsync(factory, userId);

        await using var context = fixture.CreateContext();

        Assert.False(await context.RiskPredictions.AnyAsync(row => row.UserId == userId));
    }

    // ---- Storing a forecast ---------------------------------------------------

    [Fact]
    public async Task A_forecast_is_stored_and_comes_back_whole()
    {
        var ai = FakeAiService.Unreachable().ThenPredictingRisk(
            FakeAiService.PredictingRisk(
                21,
                ("weekday_spike", "В петък желанието обикновено е по-силно.", "Планирай петъка предварително.")));

        using var factory = CreateFactory(ai);
        var (client, _, userId) = await SignedInAsync(factory);

        await CreateEntryAsync(client);
        await RefreshAsync(factory, userId);

        var predictions = await PredictionsAsync(client);

        Assert.Equal(RiskPredictionStatuses.Ok, predictions.Status);
        Assert.Equal(21, predictions.EntryCount);
        Assert.Equal(14, predictions.MinimumEntries);
        Assert.NotNull(predictions.GeneratedAt);

        var prediction = Assert.Single(predictions.Predictions);

        Assert.Equal("weekday_spike", prediction.Kind);
        Assert.Equal("В петък желанието обикновено е по-силно.", prediction.Statement);
        Assert.Equal("Планирай петъка предварително.", prediction.Strategy);
    }

    // A forecast is a current reading, not a history: a second run replaces
    // the first rather than sitting beside it.
    [Fact]
    public async Task A_second_forecast_supersedes_the_first_rather_than_accumulating()
    {
        var ai = FakeAiService.Unreachable().ThenPredictingRisk(
            FakeAiService.PredictingRisk(14, ("trigger_correlation", "Стресът се повтаря.", "Опитай разходка.")));

        using var factory = CreateFactory(ai);
        var (client, _, userId) = await SignedInAsync(factory);

        await CreateEntryAsync(client);
        await RefreshAsync(factory, userId);

        var first = await PredictionsAsync(client);

        await RefreshAsync(factory, userId, force: true);

        var second = await PredictionsAsync(client);

        await using var context = fixture.CreateContext();

        Assert.Single(await context.RiskPredictions.Where(row => row.UserId == userId).ToListAsync());
        Assert.True(second.GeneratedAt >= first.GeneratedAt);
    }

    // Enough diary to forecast from and nothing correlated is a different
    // fact from too little diary to forecast from at all.
    [Fact]
    public async Task Finding_no_pattern_is_stored_as_ok_rather_than_as_missing_data()
    {
        var ai = FakeAiService.Unreachable().ThenPredictingRisk(FakeAiService.PredictingRiskWithNoPattern(21));

        using var factory = CreateFactory(ai);
        var (client, _, userId) = await SignedInAsync(factory);

        await CreateEntryAsync(client);
        await RefreshAsync(factory, userId);

        var predictions = await PredictionsAsync(client);

        Assert.Equal(RiskPredictionStatuses.Ok, predictions.Status);
        Assert.Empty(predictions.Predictions);
        Assert.Equal(21, predictions.EntryCount);
    }

    // A short diary comes back as not-enough-data from the AI service too,
    // and the backend stores that rather than translating it into "no
    // patterns" — never a low-confidence guess presented as fact.
    [Fact]
    public async Task A_short_diary_is_stored_as_not_enough_data()
    {
        var ai = FakeAiService.Unreachable().ThenPredictingRisk(FakeAiService.PredictingRiskAsTooShort(5));

        using var factory = CreateFactory(ai);
        var (client, _, userId) = await SignedInAsync(factory);

        await CreateEntryAsync(client);
        await RefreshAsync(factory, userId);

        var predictions = await PredictionsAsync(client);

        Assert.Equal(RiskPredictionStatuses.NotEnoughData, predictions.Status);
        Assert.Equal(5, predictions.EntryCount);
        Assert.Equal(14, predictions.MinimumEntries);
        Assert.Empty(predictions.Predictions);
    }

    // ---- What goes over the wire ----------------------------------------------

    // Deliberately a leaner bundle than diary analysis gets: mood, whether the
    // day was used, what helped, and the note are all irrelevant to a
    // forecast and none of them are sent.
    [Fact]
    public async Task The_diary_bundle_sent_is_the_lean_shape_not_the_whole_row()
    {
        var ai = FakeAiService.Unreachable().ThenPredictingRisk(FakeAiService.PredictingRiskWithNoPattern(1));

        using var factory = CreateFactory(ai);
        var (client, _, userId) = await SignedInAsync(factory);

        await CreateEntryAsync(client, new
        {
            mood = 2,
            craving = 9,
            usedToday = true,
            triggers = new[] { "стрес" },
            note = "Пиша неща, които не казвам на никого.",
        });

        await RefreshAsync(factory, userId);

        var sent = JsonDocument.Parse(ai.PredictRiskRequests[^1]).RootElement;
        var entry = sent.GetProperty("diary")[0];

        Assert.Equal(9, entry.GetProperty("craving").GetInt32());
        Assert.Equal("стрес", entry.GetProperty("triggers")[0].GetString());
        Assert.False(entry.TryGetProperty("mood", out _));
        Assert.False(entry.TryGetProperty("usedToday", out _));
        Assert.False(entry.TryGetProperty("note", out _));
        Assert.DoesNotContain("не казвам на никого", ai.PredictRiskRequests[^1]);
    }

    // The cross-signal half of this feature: a chat turn's emotion tag is
    // gathered alongside the diary and forwarded on the day it was sent.
    [Fact]
    public async Task Chat_emotion_tags_are_forwarded_to_the_ai_service()
    {
        var ai = FakeAiService.Scoring(45, RiskLevels.Moderate)
            .ThenClassifyingEmotion(FakeAiService.ClassifyingEmotion("sad"))
            .ThenPredictingRisk(FakeAiService.PredictingRiskWithNoPattern(1));
        var llm = FakeLlmService.Replying("Разбирам те.");

        using var factory = CreateFactory(ai, llm);
        var (client, token, userId) = await SignedInAsync(factory);

        await using (var connection = BuildConnection(factory, token))
        {
            await connection.StartAsync();
            await ChatTurnFailedAsync(connection, "Тежък ден.");
        }

        await CreateEntryAsync(client);
        await RefreshAsync(factory, userId);

        var sent = JsonDocument.Parse(ai.PredictRiskRequests[^1]).RootElement;
        var chat = Assert.Single(sent.GetProperty("chat").EnumerateArray());

        // Whatever the trained classifier (TASK-034) made of the message —
        // this backend forwards the stored row's own tag rather than
        // assuming a vocabulary of its own.
        Assert.Equal("sad", chat.GetProperty("emotionTag").GetString());
    }

    // The other cross-signal half: a completed task is gathered alongside the
    // diary and forwarded with the day it was due.
    [Fact]
    public async Task Completed_task_signals_are_forwarded_to_the_ai_service()
    {
        var ai = FakeAiService.Scoring(45, RiskLevels.Moderate)
            .ThenPlanning(FakeAiService.Planning(
                "Първата крачка",
                ("Говори с един човек днес", 0),
                ("Раздвижи се 20 минути", 1)))
            .ThenPredictingRisk(FakeAiService.PredictingRiskWithNoPattern(1));

        using var factory = CreateFactory(ai);
        var (client, _, userId) = await SignedInAsync(factory);

        var plan = await PlanAsync(client);
        var dueToday = plan.Tasks.Single(task => task.DueDate == Today());

        await CompleteAsync(client, dueToday.TaskId);
        await CreateEntryAsync(client);

        await RefreshAsync(factory, userId);

        var sent = JsonDocument.Parse(ai.PredictRiskRequests[^1]).RootElement;
        var task = Assert.Single(sent.GetProperty("tasks").EnumerateArray());

        Assert.True(task.GetProperty("completed").GetBoolean());
        Assert.Equal(Today().ToString("yyyy-MM-dd"), task.GetProperty("entryDate").GetString());
    }

    // A task not yet due is not a miss, and must not be forwarded as one —
    // the same rule TaskAdaptationService.HistoryForAsync applies.
    [Fact]
    public async Task An_unstarted_tasks_future_day_is_not_forwarded()
    {
        var ai = FakeAiService.Unreachable().ThenPredictingRisk(FakeAiService.PredictingRiskWithNoPattern(1));

        using var factory = CreateFactory(ai);
        var (client, _, userId) = await SignedInAsync(factory);

        var plan = await PlanAsync(client);

        // PlanGeneratorService always dates something today (see
        // PlanGeneratorServiceTests.Something_is_doable_today), so a plan
        // fresh out of generation is not this test's "nothing has arrived
        // yet" case — pushed thirty days out here instead, directly, the same
        // way TaskAdaptationTests.BackdateAsync moves dates the other way.
        await using (var context = fixture.CreateContext())
        {
            await context.ActionPlanTasks
                .Where(task => task.ActionPlanId == Guid.Parse(plan.PlanId))
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    task => task.DueDate, task => task.DueDate!.Value.AddDays(30)));
        }

        await CreateEntryAsync(client);

        await RefreshAsync(factory, userId);

        var sent = JsonDocument.Parse(ai.PredictRiskRequests[^1]).RootElement;

        Assert.Equal(0, sent.GetProperty("tasks").GetArrayLength());
    }

    // Only the caller's own history. Sending someone else's would be the
    // worst possible bug in the most private thing this app stores.
    [Fact]
    public async Task Only_the_users_own_history_is_forecast_from()
    {
        var ai = FakeAiService.Unreachable().ThenPredictingRisk(FakeAiService.PredictingRiskWithNoPattern(1));

        using var factory = CreateFactory(ai);

        var (stranger, _, _) = await SignedInAsync(factory);
        await CreateEntryAsync(stranger, new { mood = 1, craving = 10, usedToday = true });

        var (client, _, userId) = await SignedInAsync(factory);
        await CreateEntryAsync(client, new { mood = 4, craving = 1, usedToday = false });

        await RefreshAsync(factory, userId);

        var sent = JsonDocument.Parse(ai.PredictRiskRequests[^1]).RootElement;

        Assert.Equal(1, sent.GetProperty("diary").GetArrayLength());
        Assert.Equal(1, sent.GetProperty("diary")[0].GetProperty("craving").GetInt32());
    }

    // ---- Never inline with a live chat turn or a diary save ------------------

    // The hard requirement of this feature: sending a chat message must not
    // wait on a forecast. With the AI service refusing every /predict-risk
    // call, a chat turn still succeeds.
    [Fact]
    public async Task Sending_a_chat_message_succeeds_while_risk_prediction_is_failing()
    {
        var ai = FakeAiService.Scoring(45, RiskLevels.Moderate)
            .ThenClassifyingEmotion(FakeAiService.ClassifyingEmotion("neutral"))
            .ThenPredictingRisk(FakeAiService.Failing());
        var llm = FakeLlmService.Replying("Разбирам те.");

        using var factory = CreateFactory(ai, llm);
        var (_, token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var failed = await ChatTurnFailedAsync(connection, "Здравей.");

        Assert.False(failed);
    }

    // And a diary save is equally untouched: no request to /predict-risk is
    // ever made from the save path itself, only from the sweep this suite
    // drives directly everywhere else.
    [Fact]
    public async Task Saving_a_diary_entry_never_calls_predict_risk()
    {
        var ai = FakeAiService.Unreachable();
        using var factory = CreateFactory(ai);
        var (client, _, _) = await SignedInAsync(factory);

        await CreateEntryAsync(client);

        Assert.Equal(0, ai.PredictRiskCalls);
    }

    // ---- When the AI service is unavailable -----------------------------------

    // The last good forecast stands. There is deliberately no local fallback:
    // a prediction this backend invented would be a claim about someone's own
    // days made by code that has never looked at them.
    [Fact]
    public async Task An_unreachable_ai_service_leaves_the_stored_forecast_alone()
    {
        var working = FakeAiService.Unreachable().ThenPredictingRisk(
            FakeAiService.PredictingRisk(21, ("emotion_correlation", "«тревожност» се повтаря.", "Обади се на някого.")));

        using var factory = CreateFactory(working);
        var (client, _, userId) = await SignedInAsync(factory);

        await CreateEntryAsync(client);
        await RefreshAsync(factory, userId);

        var stored = await PredictionsAsync(client);

        using var broken = CreateFactory(FakeAiService.Unreachable().ThenPredictingRisk(FakeAiService.Unreachable()));

        await RefreshAsync(broken, userId, force: true);

        var after = await PredictionsAsync(client);

        Assert.Equal(stored.GeneratedAt, after.GeneratedAt);
        Assert.Equal("«тревожност» се повтаря.", Assert.Single(after.Predictions).Statement);
    }

    // A status this backend has never heard of must not be written into a row
    // and read back later by a screen with no idea what to render for it.
    [Fact]
    public async Task An_unknown_status_is_refused_rather_than_stored()
    {
        var ai = FakeAiService.Unreachable().ThenPredictingRisk(FakeAiService.PredictingRiskWithAnUnknownStatus());

        using var factory = CreateFactory(ai);
        var (client, _, userId) = await SignedInAsync(factory);

        await CreateEntryAsync(client);

        Assert.False(await RefreshAsync(factory, userId));

        await using var context = fixture.CreateContext();

        Assert.False(await context.RiskPredictions.AnyAsync(row => row.UserId == userId));
    }

    // A forecast with nothing to do about it is dropped rather than shown —
    // the same rule DiaryInsightSet.From applies.
    [Fact]
    public async Task A_prediction_with_no_strategy_is_dropped()
    {
        var ai = FakeAiService.Unreachable().ThenPredictingRisk(
            FakeAiService.PredictingRisk(
                21,
                ("trigger_correlation", "Стресът се повтаря.", "   "),
                ("weekday_spike", "Петъкът е по-тежък.", "Планирай предварително.")));

        using var factory = CreateFactory(ai);
        var (client, _, userId) = await SignedInAsync(factory);

        await CreateEntryAsync(client);
        await RefreshAsync(factory, userId);

        var prediction = Assert.Single((await PredictionsAsync(client)).Predictions);

        Assert.Equal("weekday_spike", prediction.Kind);
    }

    // ---- The nightly sweep -----------------------------------------------------

    [Fact]
    public async Task The_nightly_sweep_forecasts_for_someone_nobody_has_asked_about()
    {
        var ai = FakeAiService.Unreachable().ThenPredictingRisk(
            FakeAiService.PredictingRisk(21, ("weekday_spike", "Петъкът е по-тежък.", "Планирай предварително.")));

        using var factory = CreateFactory(ai);
        var (client, _, userId) = await SignedInAsync(factory);

        await CreateEntryAsync(client);

        var swept = await factory.Services
            .GetRequiredService<DailyRiskPredictionJob>()
            .RunOnceAsync();

        Assert.True(swept >= 1, "the sweep forecast for nobody at all");

        await using var context = fixture.CreateContext();

        var row = await context.RiskPredictions.SingleAsync(prediction => prediction.UserId == userId);

        Assert.Equal(RiskPredictionStatuses.Ok, row.Status);
    }

    // A forecast taken minutes ago is not retaken.
    [Fact]
    public async Task A_current_forecast_is_not_retaken()
    {
        var ai = FakeAiService.Unreachable().ThenPredictingRisk(FakeAiService.PredictingRiskWithNoPattern(1));

        using var factory = CreateFactory(ai);
        var (client, _, userId) = await SignedInAsync(factory);

        await CreateEntryAsync(client);

        Assert.True(await RefreshAsync(factory, userId));

        var calls = ai.PredictRiskCalls;

        Assert.False(await RefreshAsync(factory, userId));
        Assert.Equal(calls, ai.PredictRiskCalls);
    }

    // ---- Access -----------------------------------------------------------------

    [Fact]
    public async Task Predictions_require_a_session()
    {
        using var factory = CreateFactory();

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await factory.CreateClient().GetAsync("/risk-predictions")).StatusCode);
    }

    [Fact]
    public async Task One_persons_predictions_are_not_another_persons()
    {
        var ai = FakeAiService.Unreachable().ThenPredictingRisk(
            FakeAiService.PredictingRisk(21, ("weekday_spike", "Петъкът е по-тежък.", "Планирай предварително.")));

        using var factory = CreateFactory(ai);

        var (writer, _, writerId) = await SignedInAsync(factory);
        await CreateEntryAsync(writer);
        await RefreshAsync(factory, writerId);

        var (stranger, _, _) = await SignedInAsync(factory);

        var theirs = await PredictionsAsync(stranger);

        Assert.Equal(RiskPredictionStatuses.NotEnoughData, theirs.Status);
        Assert.Empty(theirs.Predictions);
    }

    // ---- Helpers ----------------------------------------------------------------

    private WardlineApiFactory CreateFactory(FakeAiService? ai = null, FakeLlmService? llm = null) =>
        new(connectionString: fixture.ConnectionString, aiHandler: ai, llmHandler: llm);

    // Drains a streamed chat turn and reports whether it failed — this
    // suite only ever cares about that, and about the emotion tag the turn
    // persisted, never about the reply text itself.
    private static async Task<bool> ChatTurnFailedAsync(HubConnection connection, string text)
    {
        var channel = await connection.StreamAsChannelAsync<ChatStreamChunk>("SendMessage", text);
        var isError = false;

        await foreach (var chunk in channel.ReadAllAsync())
        {
            if (chunk.IsFinal)
            {
                isError = chunk.IsError;
            }
        }

        return isError;
    }

    private static DateOnly Today() => DateOnly.FromDateTime(DateTime.UtcNow);

    private static HubConnection BuildConnection(WardlineApiFactory factory, string? token) =>
        new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/chat", options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;

                if (token is not null)
                {
                    options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                }
            })
            .Build();

    // Runs the refresh the nightly sweep runs, in the foreground.
    private static async Task<bool> RefreshAsync(
        WardlineApiFactory factory, Guid userId, bool force = false)
    {
        using var scope = factory.Services.CreateScope();

        return await scope.ServiceProvider
            .GetRequiredService<RiskPredictionService>()
            .RefreshAsync(userId, force);
    }

    private static async Task<RiskPredictionsResponse> PredictionsAsync(HttpClient client)
    {
        var predictions = await client.GetFromJsonAsync<RiskPredictionsResponse>("/risk-predictions");

        Assert.NotNull(predictions);

        return predictions;
    }

    private static async Task<DiaryEntryResponse> CreateEntryAsync(HttpClient client, object? body = null)
    {
        var response = await client.PostAsJsonAsync(
            "/diary-entries", body ?? new { mood = 3, craving = 3, usedToday = false });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var entry = await response.Content.ReadFromJsonAsync<DiaryEntryResponse>();

        Assert.NotNull(entry);

        return entry;
    }

    private static async Task<ActionPlanResponse> PlanAsync(HttpClient client)
    {
        var questions = await client.GetFromJsonAsync<RiskAssessmentQuestionsResponse>(
            "/risk-assessment/questions");

        var answers = questions!.Questions
            .Select(question => new { questionId = question.Id, value = question.Options[0].Value })
            .ToArray();

        var submitted = await client.PostAsJsonAsync("/risk-assessment/submit", new { answers });
        submitted.EnsureSuccessStatusCode();

        var assessment = await submitted.Content.ReadFromJsonAsync<RiskAssessmentSubmittedResponse>();

        var generated = await client.PostAsync($"/action-plans/generate/{assessment!.AssessmentId}", null);
        generated.EnsureSuccessStatusCode();

        return (await generated.Content.ReadFromJsonAsync<ActionPlanResponse>())!;
    }

    private static async Task CompleteAsync(HttpClient client, string taskId)
    {
        var response = await client.PatchAsync($"/action-plan-tasks/{taskId}/complete", null);
        response.EnsureSuccessStatusCode();
    }

    private static async Task<(HttpClient Client, string Token, Guid UserId)> SignedInAsync(
        WardlineApiFactory factory)
    {
        var client = factory.CreateClient();

        var created = await client.PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        // Problem mode: what PlanAsync's questionnaire and plan generation
        // both require, and what ChatHub resolves to the psychologist
        // persona regardless of — set unconditionally so every test in this
        // suite can use either path.
        var chosen = await client.PatchAsJsonAsync("/profile/mode", new { mode = UserModes.Problem });
        chosen.EnsureSuccessStatusCode();

        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");

        return (client, session.SessionToken, Guid.Parse(profile!.UserId));
    }
}
