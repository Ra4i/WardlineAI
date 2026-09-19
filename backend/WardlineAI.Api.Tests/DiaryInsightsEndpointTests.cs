using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace WardlineAI.Api.Tests;

// Diary pattern analysis, from this backend's side of the line.
//
// What a given diary means is DiaryInsightsAnalyzer's decision, and
// DiaryInsightsAnalyzerTests is where "three high Fridays produce a Friday
// insight" is proved directly against the pure function, with a synthetic
// history built the way a real diary would look. Nothing here re-tests that
// — the histories seeded below exist only to give a real, deterministic
// reading for the storage/scheduling assertions to check against. What is
// tested here is everything this backend owns: that a fresh account is told
// there is not enough data rather than shown an invented pattern, that a
// reading is stored and superseded rather than accumulated, and that
// analysis never delays a diary save.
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
        Assert.Equal(DiaryInsightsAnalyzer.MinimumEntries, insights.MinimumEntries);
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

    // The verification case: a synthetic three-week history with an obvious
    // Friday craving spike yields a matching, numerically-grounded insight.
    [Fact]
    public async Task A_reading_is_stored_and_comes_back_whole()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await SeedFridaySpikeAsync(userId);
        await RefreshAsync(factory, userId);

        var insights = await InsightsAsync(client);

        Assert.Equal(DiaryInsightStatuses.Ok, insights.Status);
        Assert.Equal(21, insights.EntryCount);
        Assert.Equal(DiaryInsightsAnalyzer.MinimumEntries, insights.MinimumEntries);
        Assert.NotNull(insights.GeneratedAt);

        var insight = Assert.Single(insights.Insights);

        Assert.Equal(DiaryInsightsAnalyzer.KindCravingDay, insight.Kind);
        Assert.Contains("петък", insight.Statement, StringComparison.Ordinal);
        Assert.Contains("8.0", insight.Statement, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(insight.Strategy));
    }

    // Insights are a current reading, not a history: a second analysis replaces
    // the first rather than sitting beside it. Otherwise the screen could show a
    // pattern that has since passed.
    [Fact]
    public async Task A_second_reading_supersedes_the_first_rather_than_accumulating()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await SeedFridaySpikeAsync(userId);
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
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        // Flat: the same mood and craving every day, nothing for any detector
        // to find.
        await SeedFlatWeeksAsync(userId, days: 21, mood: 3, craving: 3);
        await RefreshAsync(factory, userId);

        var insights = await InsightsAsync(client);

        Assert.Equal(DiaryInsightStatuses.Ok, insights.Status);
        Assert.Empty(insights.Insights);
        Assert.Equal(21, insights.EntryCount);
    }

    // A short diary is stored as not-enough-data too, rather than translated
    // into "no patterns".
    [Fact]
    public async Task A_short_diary_is_stored_as_not_enough_data()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await SeedFlatWeeksAsync(userId, days: 3, mood: 3, craving: 3);
        await RefreshAsync(factory, userId);

        var insights = await InsightsAsync(client);

        Assert.Equal(DiaryInsightStatuses.NotEnoughData, insights.Status);
        Assert.Equal(3, insights.EntryCount);

        // And the threshold is carried through, so the screen can say how much
        // more is needed without keeping its own copy of a number it does not
        // own.
        Assert.Equal(DiaryInsightsAnalyzer.MinimumEntries, insights.MinimumEntries);
        Assert.Empty(insights.Insights);
    }

    // Only the caller's own diary. Sending someone else's would be the worst
    // possible bug in the most private thing this app stores.
    [Fact]
    public async Task Only_the_users_own_entries_are_analysed()
    {
        using var factory = CreateFactory();

        var stranger = await SignedInAsync(factory);
        await SeedFridaySpikeAsync(await UserIdAsync(stranger));

        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);
        await SeedFlatWeeksAsync(userId, days: 21, mood: 3, craving: 3);

        await RefreshAsync(factory, userId);

        var insights = await InsightsAsync(client);

        // This account's own flat diary: enough entries, no pattern in
        // them — never the stranger's Friday spike.
        Assert.Equal(DiaryInsightStatuses.Ok, insights.Status);
        Assert.Equal(21, insights.EntryCount);
        Assert.Empty(insights.Insights);
    }

    // ---- Analysis never gets in the diary's way -----------------------------

    // The hard requirement of this feature: writing an entry must not wait on
    // analysing a fortnight of diary.
    [Fact]
    public async Task Saving_an_entry_succeeds_without_waiting_on_analysis()
    {
        using var factory = CreateFactory();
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
        using var factory = CreateFactory();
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
        using var factory = CreateFactory();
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
        using var factory = CreateFactory();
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

    // ---- The nightly sweep --------------------------------------------------

    // The catch-up path, for someone who wrote for weeks and then stopped: their
    // reading is about a window that has moved on, and nothing they do will
    // trigger a refresh because they are not writing any more.
    [Fact]
    public async Task The_nightly_sweep_analyses_a_diary_nobody_has_asked_about()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await SeedFridaySpikeAsync(userId);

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
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await SeedFlatWeeksAsync(userId, days: 21, mood: 3, craving: 3);

        Assert.True(await RefreshAsync(factory, userId));

        // Nothing new has been written since, and the reading is not stale
        // yet, so a second refresh (without forcing it) does nothing.
        Assert.False(await RefreshAsync(factory, userId));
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
        using var factory = CreateFactory();

        var writer = await SignedInAsync(factory);
        await SeedFridaySpikeAsync(await UserIdAsync(writer));
        await RefreshAsync(factory, await UserIdAsync(writer));

        var stranger = await SignedInAsync(factory);

        var theirs = await InsightsAsync(stranger);

        Assert.Equal(DiaryInsightStatuses.NotEnoughData, theirs.Status);
        Assert.Empty(theirs.Insights);
    }

    // ---- Helpers ------------------------------------------------------------

    private WardlineApiFactory CreateFactory() => new(connectionString: fixture.ConnectionString);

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

    private static DateOnly Today() => DateOnly.FromDateTime(DateTime.UtcNow);

    // Twenty-one days ending today, one entry each, all the same mood and
    // craving — nothing for any detector to find, but enough to look at.
    private async Task SeedFlatWeeksAsync(Guid userId, int days, int mood, int craving)
    {
        var start = Today().AddDays(-(days - 1));

        await SeedAsync(userId, Enumerable.Range(0, days).Select(day => (start.AddDays(day), mood, craving)));
    }

    // Three weeks ending today in which Fridays run noticeably harder than the
    // rest — the pattern the task names. Not flat otherwise: the other days
    // vary between 2 and 4, so the detector has to find the day rather than the
    // one number that differs. Mirrors DiaryInsightsAnalyzerTests.FridayHistory.
    private async Task SeedFridaySpikeAsync(Guid userId)
    {
        var start = Today().AddDays(-20);

        var ordinary = new Dictionary<DayOfWeek, int>
        {
            [DayOfWeek.Monday] = 3,
            [DayOfWeek.Tuesday] = 2,
            [DayOfWeek.Wednesday] = 3,
            [DayOfWeek.Thursday] = 4,
            [DayOfWeek.Saturday] = 3,
            [DayOfWeek.Sunday] = 2,
        };

        var rows = Enumerable.Range(0, 21).Select(day =>
        {
            var date = start.AddDays(day);
            var craving = date.DayOfWeek == DayOfWeek.Friday ? 8 : ordinary[date.DayOfWeek];

            return (date, Mood: 3, craving);
        });

        await SeedAsync(userId, rows);
    }

    // Written directly rather than through repeated POSTs: these tests are
    // about what DiaryInsightsService does with a window of diary already in
    // place, not about the entry-creation endpoint, which DiaryEntriesEndpointTests
    // already covers on its own.
    private async Task SeedAsync(Guid userId, IEnumerable<(DateOnly Date, int Mood, int Craving)> rows)
    {
        await using var context = fixture.CreateContext();

        var now = DateTimeOffset.UtcNow;

        foreach (var (date, mood, craving) in rows)
        {
            context.JournalEntries.Add(new JournalEntry
            {
                UserId = userId,
                EntryDate = date,
                Mood = mood,
                Craving = craving,
                UsedToday = false,
                Triggers = DiaryTags.Empty,
                WhatHelped = DiaryTags.Empty,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        await context.SaveChangesAsync();
    }
}
