using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class DiaryInsightsEndpointTests(PostgresFixture fixture)
{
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

    [Fact]
    public async Task Insights_are_always_a_200_even_with_nothing_to_show()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/diary-insights")).StatusCode);
    }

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

        await using var context = fixture.CreateContext();

        Assert.Single(await context.DiaryInsights.Where(row => row.UserId == userId).ToListAsync());
        Assert.True(second.GeneratedAt >= first.GeneratedAt);
    }

    [Fact]
    public async Task Finding_no_pattern_is_stored_as_ok_rather_than_as_missing_data()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await SeedFlatWeeksAsync(userId, days: 21, mood: 3, craving: 3);
        await RefreshAsync(factory, userId);

        var insights = await InsightsAsync(client);

        Assert.Equal(DiaryInsightStatuses.Ok, insights.Status);
        Assert.Empty(insights.Insights);
        Assert.Equal(21, insights.EntryCount);
    }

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

        Assert.Equal(DiaryInsightsAnalyzer.MinimumEntries, insights.MinimumEntries);
        Assert.Empty(insights.Insights);
    }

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

        Assert.Equal(DiaryInsightStatuses.Ok, insights.Status);
        Assert.Equal(21, insights.EntryCount);
        Assert.Empty(insights.Insights);
    }

    [Fact]
    public async Task Saving_an_entry_succeeds_without_waiting_on_analysis()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var response = await client.PostAsJsonAsync(
            "/diary-entries", new { mood = 3, craving = 4, usedToday = false });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Diary_crud_is_untouched_by_insights()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var created = await CreateEntryAsync(client, new { mood = 5, craving = 0, usedToday = false });

        var page = await client.GetFromJsonAsync<DiaryEntryPageResponse>("/diary-entries");

        Assert.Equal(created.EntryId, Assert.Single(page!.Entries).EntryId);
    }

    [Fact]
    public async Task Storing_an_entry_asks_for_a_refresh()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        var queue = Queue(factory);

        await DrainAsync(queue);

        await CreateEntryAsync(client);

        Assert.Contains(userId, await DrainAsync(queue));
    }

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

        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Single(await DrainAsync(queue), userId);
    }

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

    [Fact]
    public async Task A_current_reading_is_not_retaken()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);
        var userId = await UserIdAsync(client);

        await SeedFlatWeeksAsync(userId, days: 21, mood: 3, craving: 3);

        Assert.True(await RefreshAsync(factory, userId));

        Assert.False(await RefreshAsync(factory, userId));
    }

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

    private WardlineApiFactory CreateFactory() => new(connectionString: fixture.ConnectionString);

    private static DiaryInsightsQueue Queue(WardlineApiFactory factory) =>
        factory.Services.GetRequiredService<DiaryInsightsQueue>();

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
        }

        return drained;
    }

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

    private async Task SeedFlatWeeksAsync(Guid userId, int days, int mood, int craving)
    {
        var start = Today().AddDays(-(days - 1));

        await SeedAsync(userId, Enumerable.Range(0, days).Select(day => (start.AddDays(day), mood, craving)));
    }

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
