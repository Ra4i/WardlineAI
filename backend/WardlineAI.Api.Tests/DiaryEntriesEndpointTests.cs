using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class DiaryEntriesEndpointTests(PostgresFixture fixture)
{
    [Fact]
    public async Task An_entry_is_stored_and_comes_back_whole()
    {
        var client = await SignedInAsync();

        var created = await CreateAsync(client, new
        {
            mood = 4,
            craving = 7,
            usedToday = false,
            triggers = new[] { "стрес", "сам вкъщи" },
            whatHelped = new[] { "разходка" },
            note = "Тежка вечер, но се справих.",
        });

        Assert.Equal(4, created.Mood);
        Assert.Equal(7, created.Craving);
        Assert.False(created.UsedToday);
        Assert.Equal(["стрес", "сам вкъщи"], created.Triggers);
        Assert.Equal(["разходка"], created.WhatHelped);
        Assert.Equal("Тежка вечер, но се справих.", created.Note);
        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow), created.EntryDate);
        Assert.True(created.IsEditable);
    }

    [Fact]
    public async Task An_entry_is_readable_afterwards_and_stored_on_the_row()
    {
        var client = await SignedInAsync();

        var created = await CreateAsync(client, Plain(mood: 2, craving: 9, usedToday: true));

        var reread = await client.GetFromJsonAsync<DiaryEntryResponse>($"/diary-entries/{created.EntryId}");

        Assert.Equal(created.EntryId, reread!.EntryId);
        Assert.Equal(2, reread.Mood);
        Assert.True(reread.UsedToday);

        await using var context = fixture.CreateContext();
        var row = await context.JournalEntries.SingleAsync(e => e.Id == Guid.Parse(created.EntryId));

        Assert.Equal(2, row.Mood);
        Assert.Equal(9, row.Craving);
        Assert.True(row.UsedToday);
    }

    [Fact]
    public async Task Used_today_is_required()
    {
        var client = await SignedInAsync();

        var response = await client.PostAsJsonAsync(
            "/diary-entries", new { mood = 3, craving = 3 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(6, 5)]
    [InlineData(-1, 5)]
    [InlineData(3, -1)]
    [InlineData(3, 11)]
    [InlineData(99, 99)]
    public async Task An_implausible_scale_value_is_refused(int mood, int craving)
    {
        var client = await SignedInAsync();

        var response = await client.PostAsJsonAsync(
            "/diary-entries", new { mood, craving, usedToday = false });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        Assert.Empty((await ListAsync(client)).Entries);
    }

    [Theory]
    [InlineData(DiaryScales.MoodMin)]
    [InlineData(DiaryScales.MoodMax)]
    public async Task The_ends_of_the_mood_scale_are_accepted(int mood)
    {
        var client = await SignedInAsync();

        Assert.Equal(mood, (await CreateAsync(client, Plain(mood: mood))).Mood);
    }

    [Theory]
    [InlineData(DiaryScales.CravingMin)]
    [InlineData(DiaryScales.CravingMax)]
    public async Task The_ends_of_the_craving_scale_are_accepted(int craving)
    {
        var client = await SignedInAsync();

        Assert.Equal(craving, (await CreateAsync(client, Plain(craving: craving))).Craving);
    }

    [Fact]
    public async Task An_overly_long_note_is_refused()
    {
        var client = await SignedInAsync();

        var response = await client.PostAsJsonAsync(
            "/diary-entries",
            new { mood = 3, craving = 3, usedToday = false, note = new string('a', 10_001) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty((await ListAsync(client)).Entries);
    }

    [Fact]
    public async Task An_unknown_field_is_rejected_rather_than_silently_dropped()
    {
        var client = await SignedInAsync();

        var response = await client.PostAsJsonAsync(
            "/diary-entries", new { mood = 3, craving = 3, usedToday = false, moood = 5 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Tags_are_tidied_but_never_truncated()
    {
        var client = await SignedInAsync();

        var created = await CreateAsync(client, new
        {
            mood = 3,
            craving = 3,
            usedToday = false,
            triggers = new[] { "  стрес  ", "стрес", "Стрес", "", "  ", "умора" },
            whatHelped = Array.Empty<string>(),
        });

        Assert.Equal(["стрес", "умора"], created.Triggers);
    }

    [Fact]
    public async Task An_overlong_tag_is_refused_rather_than_shortened()
    {
        var client = await SignedInAsync();

        var response = await client.PostAsJsonAsync("/diary-entries", new
        {
            mood = 3,
            craving = 3,
            usedToday = false,
            triggers = new[] { new string('я', DiaryTags.MaxTagLength + 1) },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_entry_with_no_tags_at_all_is_still_a_valid_entry()
    {
        var client = await SignedInAsync();

        var created = await CreateAsync(client, Plain());

        Assert.Empty(created.Triggers);
        Assert.Empty(created.WhatHelped);
        Assert.Null(created.Note);
    }

    [Fact]
    public async Task A_retried_write_returns_the_first_entry_rather_than_storing_a_second()
    {
        var client = await SignedInAsync();
        var body = new { mood = 4, craving = 2, usedToday = false, clientEntryId = "draft-1" };

        var first = await client.PostAsJsonAsync("/diary-entries", body);
        var second = await client.PostAsJsonAsync("/diary-entries", body);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var firstEntry = await ReadAsync(first);
        var secondEntry = await ReadAsync(second);

        Assert.Equal(firstEntry.EntryId, secondEntry.EntryId);
        Assert.Single((await ListAsync(client)).Entries);
    }

    [Fact]
    public async Task Two_genuine_entries_on_one_day_are_both_kept()
    {
        var client = await SignedInAsync();

        await CreateAsync(client, Plain(craving: 8));
        await CreateAsync(client, Plain(craving: 2));

        var entries = (await ListAsync(client)).Entries;

        Assert.Equal(2, entries.Count);
        Assert.All(entries, entry => Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow), entry.EntryDate));
    }

    [Fact]
    public async Task A_client_entry_id_is_scoped_to_its_own_user()
    {
        var mine = await SignedInAsync();
        var theirs = await SignedInAsync();

        var body = new { mood = 3, craving = 3, usedToday = false, clientEntryId = "draft-1" };

        Assert.Equal(HttpStatusCode.Created, (await mine.PostAsJsonAsync("/diary-entries", body)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await theirs.PostAsJsonAsync("/diary-entries", body)).StatusCode);
    }

    [Fact]
    public async Task Entries_come_back_newest_first()
    {
        var client = await SignedInAsync();

        var first = await CreateAsync(client, Plain(mood: 1));
        var second = await CreateAsync(client, Plain(mood: 2));
        var third = await CreateAsync(client, Plain(mood: 3));

        var entries = (await ListAsync(client)).Entries;

        Assert.Equal(
            [third.EntryId, second.EntryId, first.EntryId],
            entries.Select(entry => entry.EntryId));
    }

    [Fact]
    public async Task A_long_diary_is_paged_by_cursor()
    {
        var client = await SignedInAsync();

        var written = new List<string>();
        for (var index = 0; index < 35; index++)
        {
            written.Add((await CreateAsync(client, Plain(mood: 3))).EntryId);
        }

        written.Reverse();

        var page = await ListAsync(client);

        Assert.Equal(31, page.Entries.Count);
        Assert.NotNull(page.NextCursor);
        Assert.Equal(written.Take(31), page.Entries.Select(entry => entry.EntryId));

        var rest = await ListAsync(client, page.NextCursor);

        Assert.Equal(4, rest.Entries.Count);

        Assert.Null(rest.NextCursor);
        Assert.Equal(written.Skip(31), rest.Entries.Select(entry => entry.EntryId));
    }

    [Fact]
    public async Task An_empty_diary_lists_as_empty_rather_than_failing()
    {
        var page = await ListAsync(await SignedInAsync());

        Assert.Empty(page.Entries);
        Assert.Null(page.NextCursor);
    }

    [Fact]
    public async Task A_cursor_that_is_not_one_of_your_entries_is_refused()
    {
        var client = await SignedInAsync();
        await CreateAsync(client, Plain());

        var stranger = await SignedInAsync();
        var theirs = await CreateAsync(stranger, Plain());

        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.GetAsync($"/diary-entries?cursor={theirs.EntryId}")).StatusCode);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.GetAsync("/diary-entries?cursor=not-a-guid")).StatusCode);
    }

    [Fact]
    public async Task Todays_entry_can_be_corrected()
    {
        var client = await SignedInAsync();
        var created = await CreateAsync(client, Plain(mood: 2, craving: 9, usedToday: true));

        var updated = await PatchAsync(client, created.EntryId, new
        {
            mood = 4,
            usedToday = false,
            whatHelped = new[] { "обадих се на приятел" },
        });

        Assert.Equal(4, updated.Mood);
        Assert.False(updated.UsedToday);
        Assert.Equal(["обадих се на приятел"], updated.WhatHelped);

        Assert.Equal(9, updated.Craving);
    }

    [Fact]
    public async Task An_empty_edit_changes_nothing_and_is_not_an_error()
    {
        var client = await SignedInAsync();
        var created = await CreateAsync(client, Plain(mood: 3, craving: 4, usedToday: true));

        var updated = await PatchAsync(client, created.EntryId, new { });

        Assert.Equal(3, updated.Mood);
        Assert.Equal(4, updated.Craving);
        Assert.True(updated.UsedToday);
    }

    [Fact]
    public async Task An_implausible_value_in_an_edit_is_refused_and_stores_nothing()
    {
        var client = await SignedInAsync();
        var created = await CreateAsync(client, Plain(mood: 3));

        var response = await client.PatchAsJsonAsync(
            $"/diary-entries/{created.EntryId}", new { mood = 42 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var reread = await client.GetFromJsonAsync<DiaryEntryResponse>($"/diary-entries/{created.EntryId}");

        Assert.Equal(3, reread!.Mood);
    }

    [Fact]
    public async Task Yesterdays_entry_can_no_longer_be_changed()
    {
        var client = await SignedInAsync();
        var created = await CreateAsync(client, Plain(mood: 3));

        await BackdateAsync(created.EntryId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1));

        var response = await client.PatchAsJsonAsync(
            $"/diary-entries/{created.EntryId}", new { mood = 5 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        await using var context = fixture.CreateContext();
        var row = await context.JournalEntries.SingleAsync(e => e.Id == Guid.Parse(created.EntryId));

        Assert.Equal(3, row.Mood);
    }

    [Fact]
    public async Task A_past_entry_reports_itself_as_no_longer_editable()
    {
        var client = await SignedInAsync();
        var created = await CreateAsync(client, Plain());

        Assert.True(created.IsEditable);

        await BackdateAsync(created.EntryId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1));

        var reread = await client.GetFromJsonAsync<DiaryEntryResponse>($"/diary-entries/{created.EntryId}");

        Assert.False(reread!.IsEditable);
    }

    [Fact]
    public async Task Someone_elses_entry_is_not_found()
    {
        var owner = await SignedInAsync();
        var created = await CreateAsync(owner, Plain());

        var stranger = await SignedInAsync();

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await stranger.GetAsync($"/diary-entries/{created.EntryId}")).StatusCode);

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await stranger.PatchAsJsonAsync($"/diary-entries/{created.EntryId}", new { mood = 1 })).StatusCode);
    }

    [Fact]
    public async Task A_diary_lists_only_its_own_owners_entries()
    {
        var mine = await SignedInAsync();
        await CreateAsync(mine, Plain(mood: 1));

        var theirs = await SignedInAsync();
        await CreateAsync(theirs, Plain(mood: 5));

        Assert.Equal(1, (await ListAsync(mine)).Entries.Single().Mood);
        Assert.Equal(5, (await ListAsync(theirs)).Entries.Single().Mood);
    }

    [Fact]
    public async Task An_entry_that_does_not_exist_is_not_found()
    {
        var client = await SignedInAsync();

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync($"/diary-entries/{Guid.NewGuid()}")).StatusCode);
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("POST", "")]
    [InlineData("GET", "/00000000-0000-0000-0000-000000000001")]
    [InlineData("PATCH", "/00000000-0000-0000-0000-000000000001")]
    public async Task The_diary_requires_a_session(string method, string path)
    {
        using var factory = CreateFactory();
        var anonymous = factory.CreateClient();

        var request = new HttpRequestMessage(new HttpMethod(method), $"/diary-entries{path}")
        {
            Content = JsonContent.Create(new { mood = 3, craving = 3, usedToday = false }),
        };

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.SendAsync(request)).StatusCode);
    }

    private WardlineApiFactory CreateFactory() => new(connectionString: fixture.ConnectionString);

    private static object Plain(int mood = 3, int craving = 3, bool usedToday = false) =>
        new { mood, craving, usedToday };

    private static async Task<DiaryEntryResponse> CreateAsync(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync("/diary-entries", body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return await ReadAsync(response);
    }

    private static async Task<DiaryEntryResponse> PatchAsync(
        HttpClient client, string entryId, object body)
    {
        var response = await client.PatchAsJsonAsync($"/diary-entries/{entryId}", body);

        response.EnsureSuccessStatusCode();

        return await ReadAsync(response);
    }

    private static async Task<DiaryEntryResponse> ReadAsync(HttpResponseMessage response)
    {
        var entry = await response.Content.ReadFromJsonAsync<DiaryEntryResponse>();

        Assert.NotNull(entry);

        return entry;
    }

    private static async Task<DiaryEntryPageResponse> ListAsync(HttpClient client, string? cursor = null)
    {
        var url = cursor is null ? "/diary-entries" : $"/diary-entries?cursor={cursor}";
        var page = await client.GetFromJsonAsync<DiaryEntryPageResponse>(url);

        Assert.NotNull(page);

        return page;
    }

    private async Task BackdateAsync(string entryId, DateOnly date)
    {
        await using var context = fixture.CreateContext();

        var entry = await context.JournalEntries.SingleAsync(e => e.Id == Guid.Parse(entryId));
        entry.EntryDate = date;

        await context.SaveChangesAsync();
    }

    private async Task<HttpClient> SignedInAsync()
    {
        var factory = CreateFactory();

        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        return client;
    }
}
