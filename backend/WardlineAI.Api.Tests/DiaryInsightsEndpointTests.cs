using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace WardlineAI.Api.Tests;

// Diary pattern analysis, from this backend's side of the line.
//
// What a given diary means is the AI service's decision, and its pytest suite is
// where "three high Fridays produce a Friday insight" is proved. Nothing here
// re-tests that. What is tested here is everything this backend owns: that a
// fresh account is told there is not enough data rather than shown an invented
// pattern, that a reading is stored and superseded rather than accumulated, that
// analysis never delays a diary save, and that a failure over there leaves the
// last good reading on someone's screen.
//
// The sweep and the queue are driven directly rather than by waiting for 4am or
// for a background thread to get round to it. Both go through the same
// RefreshAsync the scheduler does — only the timer is skipped — which is what
// makes any of this testable at all.
[Collection(nameof(PostgresCollection))]
public class DiaryInsightsEndpointTests(PostgresFixture fixture)
{
    // ---- A fresh account ----------------------------------------------------

    // The task's verification case. Someone who has just installed the app has a
    // diary too short to say anything about, and must be told exactly that.
    [Fact]
    public async Task A_fresh_account_is_told_there_is_not_enough_data()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var insights = await InsightsAsync(client);

        Assert.Equal(DiaryInsightStatuses.NotEnoughData, insights.Status);
        Assert.Empty(insights.Insights);
        Assert.Equal(0, insights.EntryCount);
        Assert.Null(insights.GeneratedAt);
    }

    // 200, never 404. A person with no insights has not asked for something that
    // does not exist — they are at the start of a diary, which is where everyone
    // starts, and a 404 would make the commonest case look like an error.
    [Fact]
    public async Task Insights_are_always_a_200_even_with_nothing_to_show()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/diary-insights")).StatusCode);
    }

    // Reading insights must not invent a row for someone who has never written
    // anything, or every dormant account would carry one.
    [Fact]
    public async Task Reading_insights_stores_nothing_for_an_empty_diary()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await InsightsAsync(client);
        await RefreshAsync(factory, userId);

        await using var context = fixture.CreateContext();

        Assert.False(await context.DiaryInsights.AnyAsync(row => row.UserId == userId));
    }

    // ---- Storing a reading --------------------------------------------------

    [Fact]
    public async Task A_reading_is_stored_and_comes_back_whole()
    {
        var ai = FakeAiService.Unreachable().ThenAnalysingDiary(
            FakeAiService.AnalysingDiary(
                21,
                ("craving_day_spike", "В петък желанието е по-силно.", "Планирай петъка предварително.")));

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);

        await CreateEntryAsync(client);
        await RefreshAsync(factory, await UserIdAsync(client));

        var insights = await InsightsAsync(client);

        Assert.Equal(DiaryInsightStatuses.Ok, insights.Status);
        Assert.Equal(21, insights.EntryCount);
        Assert.Equal(7, insights.MinimumEntries);
        Assert.NotNull(insights.GeneratedAt);

        var insight = Assert.Single(insights.Insights);

        Assert.Equal("craving_day_spike", insight.Kind);
        Assert.Equal("В петък желанието е по-силно.", insight.Statement);
        Assert.Equal("Планирай петъка предварително.", insight.Strategy);
    }

    // Insights are a current reading, not a history: a second analysis replaces
    // the first rather than sitting beside it. Otherwise the screen could show a
    // pattern that has since passed.
    [Fact]
    public async Task A_second_reading_supersedes_the_first_rather_than_accumulating()
    {
        var ai = FakeAiService.Unreachable().ThenAnalysingDiary(
            FakeAiService.AnalysingDiary(9, ("mood_trend", "Настроението спада.", "Кажи на един човек.")));

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await CreateEntryAsync(client);
        await RefreshAsync(factory, userId);

        var first = await InsightsAsync(client);

        await RefreshAsync(factory, userId, force: true);

        var second = await InsightsAsync(client);

        // One row, and the newer reading is the one that answers.
        await using var context = fixture.CreateContext();

        Assert.Single(await context.DiaryInsights.Where(row => row.UserId == userId).ToListAsync());
        Assert.True(second.GeneratedAt >= first.GeneratedAt);
    }

    // Enough diary to look at and nothing in it is a different fact from too
    // little diary to look at, and the two must stay distinguishable all the way
    // to the screen — the client says something different for each.
    [Fact]
    public async Task Finding_no_pattern_is_stored_as_ok_rather_than_as_missing_data()
    {
        var ai = FakeAiService.Unreachable()
            .ThenAnalysingDiary(FakeAiService.AnalysingDiaryWithNoPattern(21));

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);

        await CreateEntryAsync(client);
        await RefreshAsync(factory, await UserIdAsync(client));

        var insights = await InsightsAsync(client);

        Assert.Equal(DiaryInsightStatuses.Ok, insights.Status);
        Assert.Empty(insights.Insights);
        Assert.Equal(21, insights.EntryCount);
    }

    // A short diary comes back as not-enough-data from the AI service too, and
    // the backend stores that rather than translating it into "no patterns".
    [Fact]
    public async Task A_short_diary_is_stored_as_not_enough_data()
    {
        var ai = FakeAiService.Unreachable()
            .ThenAnalysingDiary(FakeAiService.AnalysingDiaryAsTooShort(3));

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);

        await CreateEntryAsync(client);
        await RefreshAsync(factory, await UserIdAsync(client));

        var insights = await InsightsAsync(client);

        Assert.Equal(DiaryInsightStatuses.NotEnoughData, insights.Status);
        Assert.Equal(3, insights.EntryCount);
        Assert.Equal(7, insights.MinimumEntries);

        // And the threshold is carried through, so the screen can say how much
        // more is needed without keeping its own copy of a number it does not own.
        Assert.Empty(insights.Insights);
    }

    // ---- What goes over the wire --------------------------------------------

    [Fact]
    public async Task The_entries_themselves_are_forwarded_not_a_reference_to_them()
    {
        var ai = FakeAiService.Unreachable()
            .ThenAnalysingDiary(FakeAiService.AnalysingDiaryWithNoPattern(1));

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);

        await CreateEntryAsync(client, new
        {
            mood = 2,
            craving = 9,
            usedToday = true,
            triggers = new[] { "стрес" },
            whatHelped = new[] { "разходка" },
        });

        await RefreshAsync(factory, await UserIdAsync(client));

        var sent = JsonDocument.Parse(ai.DiaryRequests[^1]).RootElement;
        var entry = sent.GetProperty("entries")[0];

        Assert.Equal(2, entry.GetProperty("mood").GetInt32());
        Assert.Equal(9, entry.GetProperty("craving").GetInt32());
        Assert.True(entry.GetProperty("usedToday").GetBoolean());
        Assert.Equal("стрес", entry.GetProperty("triggers")[0].GetString());
        Assert.Equal("разходка", entry.GetProperty("whatHelped")[0].GetString());
    }

    // The note is the diary's free-text half. Nothing analyses it, and the way
    // that guarantee is kept is that it never leaves the database.
    [Fact]
    public async Task The_note_is_never_sent_to_the_ai_service()
    {
        var ai = FakeAiService.Unreachable()
            .ThenAnalysingDiary(FakeAiService.AnalysingDiaryWithNoPattern(1));

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);

        await CreateEntryAsync(client, new
        {
            mood = 3,
            craving = 3,
            usedToday = false,
            note = "Пиша неща, които не казвам на никого.",
        });

        await RefreshAsync(factory, await UserIdAsync(client));

        Assert.DoesNotContain("не казвам на никого", ai.DiaryRequests[^1]);
        Assert.DoesNotContain("\"note\"", ai.DiaryRequests[^1]);
    }

    // Only the caller's own diary. Sending someone else's would be the worst
    // possible bug in the most private thing this app stores.
    [Fact]
    public async Task Only_the_users_own_entries_are_analysed()
    {
        var ai = FakeAiService.Unreachable()
            .ThenAnalysingDiary(FakeAiService.AnalysingDiaryWithNoPattern(1));

        using var factory = CreateFactory(ai);

        var stranger = await SignedInAsync(factory);
        await CreateEntryAsync(stranger, new
        {
            mood = 1,
            craving = 10,
            usedToday = true,
            triggers = new[] { "нещо-което-не-е-мое" },
        });

        var client = await SignedInAsync(factory);
        await CreateEntryAsync(client, new { mood = 4, craving = 1, usedToday = false });

        await RefreshAsync(factory, await UserIdAsync(client));

        var sent = JsonDocument.Parse(ai.DiaryRequests[^1]).RootElement;

        Assert.Equal(1, sent.GetProperty("entries").GetArrayLength());
        Assert.DoesNotContain("нещо-което-не-е-мое", ai.DiaryRequests[^1]);
    }

    // ---- Analysis never gets in the diary's way -----------------------------

    // The hard requirement of this feature: writing an entry must not wait on a
    // fortnight of analysis and a call to another service. With the AI service
    // hanging up on every request, a save still succeeds.
    [Fact]
    public async Task Saving_an_entry_succeeds_while_the_ai_service_is_down()
    {
        using var factory = CreateFactory(FakeAiService.Unreachable());
        var client = await SignedInAsync(factory);

        var response = await client.PostAsJsonAsync(
            "/diary-entries", new { mood = 3, craving = 4, usedToday = false });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // And the diary itself is unaffected by whatever insights are doing: the
    // entry is listable immediately, with no analysis having run.
    [Fact]
    public async Task Diary_crud_is_untouched_by_insights()
    {
        using var factory = CreateFactory(FakeAiService.Unreachable());
        var client = await SignedInAsync(factory);

        var created = await CreateEntryAsync(client, new { mood = 5, craving = 0, usedToday = false });

        var page = await client.GetFromJsonAsync<DiaryEntryPageResponse>("/diary-entries");

        Assert.Equal(created.EntryId, Assert.Single(page!.Entries).EntryId);
    }

    // A stored entry asks for the analysis to be redone. The queue write is
    // non-blocking and its result ignored, so this asserts the request was made
    // rather than that anything came of it.
    [Fact]
    public async Task Storing_an_entry_asks_for_a_refresh()
    {
        using var factory = CreateFactory(FakeAiService.Unreachable());
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        var queue = Queue(factory);

        // Drained first, so what is counted below is this entry's request rather
        // than anything the sign-in left behind.
        await DrainAsync(queue);

        await CreateEntryAsync(client);

        Assert.Contains(userId, await DrainAsync(queue));
    }

    // A retry stored nothing, so there is nothing new to read and no reason to
    // re-analyse. Same entry, same client id, one refresh request.
    [Fact]
    public async Task A_retried_write_does_not_ask_for_a_second_refresh()
    {
        using var factory = CreateFactory(FakeAiService.Unreachable());
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        var queue = Queue(factory);
        await DrainAsync(queue);

        var body = new { mood = 3, craving = 3, usedToday = false, clientEntryId = "draft-1" };

        await client.PostAsJsonAsync("/diary-entries", body);
        var retry = await client.PostAsJsonAsync("/diary-entries", body);

        // The retry is a success that created nothing — see DiaryEntriesController.
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Single(await DrainAsync(queue), userId);
    }

    // ---- When the AI service is unavailable ---------------------------------

    // The last good reading stands. There is deliberately no local fallback: an
    // insight this backend invented would be a claim about someone's own weeks
    // made by code that has never read their diary.
    [Fact]
    public async Task An_unreachable_ai_service_leaves_the_stored_reading_alone()
    {
        var working = FakeAiService.Unreachable().ThenAnalysingDiary(
            FakeAiService.AnalysingDiary(21, ("trigger_frequency", "«стрес» се повтаря.", "Опитай разходка.")));

        using var factory = CreateFactory(working);
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await CreateEntryAsync(client);
        await RefreshAsync(factory, userId);

        var stored = await InsightsAsync(client);

        // A second factory over the same database, with analysis now failing.
        using var broken = CreateFactory(
            FakeAiService.Unreachable().ThenAnalysingDiary(FakeAiService.Unreachable()));

        await RefreshAsync(broken, userId, force: true);

        var after = await InsightsAsync(client);

        Assert.Equal(stored.GeneratedAt, after.GeneratedAt);
        Assert.Equal("«стрес» се повтаря.", Assert.Single(after.Insights).Statement);
    }

    // A status this backend has never heard of must not be written into a row
    // and read back later by a screen with no idea what to render for it.
    [Fact]
    public async Task An_unknown_status_is_refused_rather_than_stored()
    {
        var ai = FakeAiService.Unreachable()
            .ThenAnalysingDiary(FakeAiService.AnalysingDiaryWithAnUnknownStatus());

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await CreateEntryAsync(client);

        Assert.False(await RefreshAsync(factory, userId));

        await using var context = fixture.CreateContext();

        Assert.False(await context.DiaryInsights.AnyAsync(row => row.UserId == userId));
    }

    // A statement with nothing to do about it is dropped rather than shown. An
    // observation about someone's worst days, handed over with no strategy, is a
    // burden rather than an insight.
    [Fact]
    public async Task An_insight_with_no_strategy_is_dropped()
    {
        var ai = FakeAiService.Unreachable().ThenAnalysingDiary(
            FakeAiService.AnalysingDiary(
                21,
                ("trigger_frequency", "«стрес» се повтаря.", "   "),
                ("mood_trend", "Настроението се подобрява.", "Продължавай.")));

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);

        await CreateEntryAsync(client);
        await RefreshAsync(factory, await UserIdAsync(client));

        var insight = Assert.Single((await InsightsAsync(client)).Insights);

        Assert.Equal("mood_trend", insight.Kind);
    }

    // ---- The nightly sweep --------------------------------------------------

    // The catch-up path, for someone who wrote for weeks and then stopped: their
    // reading is about a window that has moved on, and nothing they do will
    // trigger a refresh because they are not writing any more.
    [Fact]
    public async Task The_nightly_sweep_analyses_a_diary_nobody_has_asked_about()
    {
        var ai = FakeAiService.Unreachable().ThenAnalysingDiary(
            FakeAiService.AnalysingDiary(21, ("helped_repeat", "«разходка» помага.", "Включвай я и в добрите дни.")));

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await CreateEntryAsync(client);

        var swept = await factory.Services
            .GetRequiredService<DailyDiaryInsightsJob>()
            .RunOnceAsync();

        Assert.True(swept >= 1, "the sweep analysed nothing at all");

        await using var context = fixture.CreateContext();

        var row = await context.DiaryInsights.SingleAsync(insights => insights.UserId == userId);

        Assert.Equal(DiaryInsightStatuses.Ok, row.Status);
    }

    // A reading taken minutes ago is not retaken. Otherwise every sweep would be
    // a full re-analysis of everyone, every night.
    [Fact]
    public async Task A_current_reading_is_not_retaken()
    {
        var ai = FakeAiService.Unreachable()
            .ThenAnalysingDiary(FakeAiService.AnalysingDiaryWithNoPattern(1));

        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await CreateEntryAsync(client);

        Assert.True(await RefreshAsync(factory, userId));

        var calls = ai.DiaryCalls;

        Assert.False(await RefreshAsync(factory, userId));
        Assert.Equal(calls, ai.DiaryCalls);
    }

    // ---- Access -------------------------------------------------------------

    [Fact]
    public async Task Insights_require_a_session()
    {
        using var factory = CreateFactory();

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await factory.CreateClient().GetAsync("/diary-insights")).StatusCode);
    }

    [Fact]
    public async Task One_persons_insights_are_not_another_persons()
    {
        var ai = FakeAiService.Unreachable().ThenAnalysingDiary(
            FakeAiService.AnalysingDiary(21, ("mood_trend", "Настроението спада.", "Кажи на един човек.")));

        using var factory = CreateFactory(ai);

        var writer = await SignedInAsync(factory);
        await CreateEntryAsync(writer);
        await RefreshAsync(factory, await UserIdAsync(writer));

        var stranger = await SignedInAsync(factory);

        var theirs = await InsightsAsync(stranger);

        Assert.Equal(DiaryInsightStatuses.NotEnoughData, theirs.Status);
        Assert.Empty(theirs.Insights);
    }

    // ---- Helpers ------------------------------------------------------------

    private WardlineApiFactory CreateFactory(FakeAiService? ai = null) =>
        new(connectionString: fixture.ConnectionString, aiHandler: ai);

    private static DiaryInsightsQueue Queue(WardlineApiFactory factory) =>
        factory.Services.GetRequiredService<DiaryInsightsQueue>();

    // Everything the queue holds right now.
    //
    // This is the only reader: appsettings.Test.json turns background analysis
    // off, so the worker never starts and nothing competes for what the
    // controller put here. The read ends on a short timer because a channel that
    // is never completed has no other end.
    private static async Task<List<Guid>> DrainAsync(DiaryInsightsQueue queue)
    {
        var drained = new List<Guid>();

        using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(250));

        try
        {
            await foreach (var userId in queue.ReadAllAsync(timeout.Token))
            {
                drained.Add(userId);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected: the queue never completes, so the read ends on the timer.
        }

        return drained;
    }

    // Runs the refresh the worker and the sweep both run, in the foreground.
    private static async Task<bool> RefreshAsync(
        WardlineApiFactory factory, Guid userId, bool force = false)
    {
        using var scope = factory.Services.CreateScope();

        return await scope.ServiceProvider
            .GetRequiredService<DiaryInsightsService>()
            .RefreshAsync(userId, force);
    }

    private static async Task<DiaryInsightsResponse> InsightsAsync(HttpClient client)
    {
        var insights = await client.GetFromJsonAsync<DiaryInsightsResponse>("/diary-insights");

        Assert.NotNull(insights);

        return insights;
    }

    private static async Task<DiaryEntryResponse> CreateEntryAsync(
        HttpClient client, object? body = null)
    {
        var response = await client.PostAsJsonAsync(
            "/diary-entries", body ?? new { mood = 3, craving = 3, usedToday = false });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var entry = await response.Content.ReadFromJsonAsync<DiaryEntryResponse>();

        Assert.NotNull(entry);

        return entry;
    }

    private static async Task<Guid> UserIdAsync(HttpClient client)
    {
        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");

        return Guid.Parse(profile!.UserId);
    }

    // A fresh anonymous session, and so a fresh empty diary — which is what lets
    // these tests assert exact contents against a shared database.
    private static async Task<HttpClient> SignedInAsync(WardlineApiFactory factory)
    {
        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        return client;
    }
}
