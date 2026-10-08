using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WardlineAI.Api.Tests;

// The diary's free text and tags are stored as ciphertext. These tests read the
// raw column values, not the API, to prove it.
[Collection(nameof(PostgresCollection))]
public class DiaryEncryptionTests(PostgresFixture fixture)
{
    private const string Note = "Тежка вечер, но се справих. Обадих се на Мария.";

    private static readonly string[] Triggers = ["стрес", "сам вкъщи"];

    private static readonly string[] WhatHelped = ["разходка"];

    // The base64 key in appsettings.Test.json; it must never reach a log.
    private const string TestKey = "dGVzdC1lbmNyeXB0aW9uLWtleS0zMi1ieXRlcyEhISE=";

    // --- round trip ----------------------------------------------------------------

    [Fact]
    public async Task An_entry_comes_back_exactly_as_it_was_written()
    {
        var (_, client, _) = await SignedInAsync();

        var created = await CreateAsync(client);
        var reread = await client.GetFromJsonAsync<DiaryEntryResponse>($"/diary-entries/{created.EntryId}");

        Assert.Equal(Note, created.Note);
        Assert.Equal(Note, reread!.Note);
        Assert.Equal(Triggers, reread.Triggers);
        Assert.Equal(WhatHelped, reread.WhatHelped);
    }

    [Fact]
    public async Task The_list_decrypts_every_entry()
    {
        var (_, client, _) = await SignedInAsync();

        await CreateAsync(client);
        await CreateAsync(client, note: "Втори запис.", triggers: ["умора"], whatHelped: []);

        var page = await client.GetFromJsonAsync<DiaryEntryPageResponse>("/diary-entries");

        Assert.Equal(2, page!.Entries.Count);
        Assert.Contains(page.Entries, entry => entry.Note == Note && entry.Triggers.SequenceEqual(Triggers));
        Assert.Contains(page.Entries, entry => entry.Note == "Втори запис." && entry.Triggers.SequenceEqual(["умора"]));
    }

    [Fact]
    public async Task An_edit_is_encrypted_too_and_reads_back()
    {
        var (_, client, _) = await SignedInAsync();
        var created = await CreateAsync(client);

        var response = await client.PatchAsJsonAsync(
            $"/diary-entries/{created.EntryId}",
            new { note = "Променена бележка.", triggers = new[] { "самота" }, whatHelped = new[] { "музика", "сън" } });

        response.EnsureSuccessStatusCode();

        var reread = await client.GetFromJsonAsync<DiaryEntryResponse>($"/diary-entries/{created.EntryId}");

        Assert.Equal("Променена бележка.", reread!.Note);
        Assert.Equal(["самота"], reread.Triggers);
        Assert.Equal(["музика", "сън"], reread.WhatHelped);

        var row = await RowAsync(created.EntryId);

        AssertNoPlaintext(row.EncryptedNote, "Променена бележка.");
        AssertNoPlaintext(row.EncryptedTriggers, "самота");
        AssertNoPlaintext(row.EncryptedWhatHelped, "музика");
    }

    [Fact]
    public async Task Clearing_the_note_removes_the_stored_value()
    {
        var (_, client, _) = await SignedInAsync();
        var created = await CreateAsync(client);

        (await client.PatchAsJsonAsync($"/diary-entries/{created.EntryId}", new { note = "   " }))
            .EnsureSuccessStatusCode();

        var reread = await client.GetFromJsonAsync<DiaryEntryResponse>($"/diary-entries/{created.EntryId}");

        Assert.Null(reread!.Note);
        Assert.Null((await RowAsync(created.EntryId)).EncryptedNote);
    }

    [Fact]
    public async Task An_entry_without_a_note_or_tags_reads_back_empty()
    {
        var (_, client, _) = await SignedInAsync();

        var created = await CreateAsync(client, note: null, triggers: [], whatHelped: []);
        var reread = await client.GetFromJsonAsync<DiaryEntryResponse>($"/diary-entries/{created.EntryId}");

        Assert.Null(reread!.Note);
        Assert.Empty(reread.Triggers);
        Assert.Empty(reread.WhatHelped);
        Assert.Null((await RowAsync(created.EntryId)).EncryptedNote);
    }

    [Fact]
    public async Task A_retry_with_the_same_client_id_returns_the_stored_entry_decrypted()
    {
        var (_, client, _) = await SignedInAsync();
        var body = new { mood = 3, craving = 4, usedToday = false, note = Note, triggers = Triggers, clientEntryId = "device-1" };

        var first = await client.PostAsJsonAsync("/diary-entries", body);
        var second = await client.PostAsJsonAsync("/diary-entries", body);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(Note, (await second.Content.ReadFromJsonAsync<DiaryEntryResponse>())!.Note);
    }

    // --- what is stored ---------------------------------------------------------------

    [Fact]
    public async Task The_stored_bytes_do_not_contain_the_text()
    {
        var (_, client, _) = await SignedInAsync();
        var created = await CreateAsync(client);

        var row = await RowAsync(created.EntryId);

        Assert.NotNull(row.EncryptedNote);
        AssertNoPlaintext(row.EncryptedNote, Note);
        AssertNoPlaintext(row.EncryptedNote, "Мария");
        AssertNoPlaintext(row.EncryptedTriggers, "стрес");
        AssertNoPlaintext(row.EncryptedTriggers, "tags");
        AssertNoPlaintext(row.EncryptedWhatHelped, "разходка");
    }

    [Fact]
    public async Task The_columns_are_bytea_and_the_plaintext_columns_are_gone()
    {
        await using var context = fixture.CreateContext();

        foreach (var column in new[] { "encrypted_note", "encrypted_triggers", "encrypted_what_helped" })
        {
            var type = await context.Database
                .SqlQuery<string>(
                    $"""
                    SELECT data_type AS "Value" FROM information_schema.columns
                    WHERE table_name = 'journal_entries' AND column_name = {column}
                    """)
                .SingleAsync();

            Assert.Equal("bytea", type);
        }

        foreach (var column in new[] { "note", "triggers", "what_helped" })
        {
            var count = await context.Database
                .SqlQuery<long>(
                    $"""
                    SELECT count(*) AS "Value" FROM information_schema.columns
                    WHERE table_name = 'journal_entries' AND column_name = {column}
                    """)
                .SingleAsync();

            Assert.Equal(0, count);
        }
    }

    [Fact]
    public async Task Two_entries_with_the_same_note_are_stored_as_different_bytes()
    {
        var (_, client, _) = await SignedInAsync();

        var first = await CreateAsync(client);
        var second = await CreateAsync(client);

        var firstBytes = (await RowAsync(first.EntryId)).EncryptedNote!;
        var secondBytes = (await RowAsync(second.EntryId)).EncryptedNote!;

        Assert.NotEqual(Convert.ToHexString(firstBytes), Convert.ToHexString(secondBytes));
    }

    // --- damaged ciphertext ---------------------------------------------------------------

    [Fact]
    public async Task A_corrupted_note_is_a_generic_error_in_the_standard_shape_and_leaks_nothing()
    {
        var logs = new CapturedLogs();
        var (_, client, factory) = await SignedInAsync(logs);
        var created = await CreateAsync(client);

        await FlipLastStoredByteAsync(created.EntryId, "encrypted_note");

        var response = await client.GetAsync($"/diary-entries/{created.EntryId}");
        var raw = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);

        var error = JsonDocument.Parse(raw).RootElement.GetProperty("error");

        Assert.Equal("internal_error", error.GetProperty("code").GetString());
        Assert.Equal("An unexpected error occurred.", error.GetProperty("message").GetString());

        // The specific exception is what the handler logged...
        var entries = logs.Snapshot();

        Assert.Contains(entries, entry => entry.Contains("DecryptionException", StringComparison.Ordinal));

        // ...and neither the response nor the log carries the text or the key.
        foreach (var text in new[] { raw }.Concat(entries))
        {
            Assert.DoesNotContain("Мария", text, StringComparison.Ordinal);
            Assert.DoesNotContain("справих", text, StringComparison.Ordinal);
            Assert.DoesNotContain(TestKey, text, StringComparison.Ordinal);
            Assert.DoesNotContain("стрес", text, StringComparison.Ordinal);
        }

        factory.Dispose();
    }

    [Fact]
    public async Task Corrupted_tags_fail_the_same_way()
    {
        var (_, client, _) = await SignedInAsync();
        var created = await CreateAsync(client);

        await FlipLastStoredByteAsync(created.EntryId, "encrypted_triggers");

        var response = await client.GetAsync("/diary-entries");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(
            "internal_error",
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetProperty("code").GetString());
    }

    // --- the readers that work on decrypted values -----------------------------------------

    [Fact]
    public async Task Insights_are_computed_from_the_decrypted_tags()
    {
        var (userId, client, factory) = await SignedInAsync();

        for (var i = 0; i < DiaryInsightsAnalyzer.MinimumEntries + 1; i++)
        {
            await CreateAsync(client, triggers: ["стрес"], whatHelped: ["разходка"]);
        }

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<DiaryInsightsService>().RefreshAsync(userId, force: true);
        }

        var insights = await client.GetFromJsonAsync<DiaryInsightsResponse>("/diary-insights");

        Assert.Equal(DiaryInsightStatuses.Ok, insights!.Status);
        Assert.Contains(insights.Insights, insight => insight.Kind == DiaryInsightsAnalyzer.KindTrigger);
        Assert.Contains(
            insights.Insights,
            insight => insight.Kind == DiaryInsightsAnalyzer.KindTrigger
                && insight.Statement.Contains("стрес", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Progress_rolls_up_a_day_whose_entries_are_encrypted()
    {
        var (_, client, factory) = await SignedInAsync();
        await CreateAsync(client);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ProgressRollupService>().RollUpDayAsync(today);
        }

        var progress = await client.GetFromJsonAsync<ProgressResponse>("/progress?range=7d");

        Assert.Contains(progress!.Snapshots, day => day.Date == today);
    }

    // --- helpers ---------------------------------------------------------------------------------

    // Damages the stored value in the database itself, as disk or tampering would.
    // (Changing the array in place through EF is not noticed by change tracking.)
    private async Task FlipLastStoredByteAsync(string entryId, string column)
    {
        await using var context = fixture.CreateContext();

        var id = Guid.Parse(entryId);

        var changed = column switch
        {
            "encrypted_note" => await context.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE journal_entries
                SET encrypted_note = set_byte(encrypted_note, octet_length(encrypted_note) - 1,
                                              get_byte(encrypted_note, octet_length(encrypted_note) - 1) # 255)
                WHERE id = {id}
                """),
            "encrypted_triggers" => await context.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE journal_entries
                SET encrypted_triggers = set_byte(encrypted_triggers, octet_length(encrypted_triggers) - 1,
                                                  get_byte(encrypted_triggers, octet_length(encrypted_triggers) - 1) # 255)
                WHERE id = {id}
                """),
            _ => throw new ArgumentOutOfRangeException(nameof(column)),
        };

        Assert.Equal(1, changed);
    }

    private static void AssertNoPlaintext(byte[]? stored, string text)
    {
        Assert.NotNull(stored);
        Assert.True(
            stored.AsSpan().IndexOf(Encoding.UTF8.GetBytes(text)) < 0,
            $"The stored bytes contain the UTF-8 text '{text}'.");
    }

    private async Task<JournalEntry> RowAsync(string entryId)
    {
        await using var context = fixture.CreateContext();

        return await context.JournalEntries.AsNoTracking().SingleAsync(e => e.Id == Guid.Parse(entryId));
    }

    private static async Task<DiaryEntryResponse> CreateAsync(
        HttpClient client,
        string? note = Note,
        string[]? triggers = null,
        string[]? whatHelped = null)
    {
        var response = await client.PostAsJsonAsync(
            "/diary-entries",
            new
            {
                mood = 3,
                craving = 5,
                usedToday = false,
                note,
                triggers = triggers ?? Triggers,
                whatHelped = whatHelped ?? WhatHelped,
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<DiaryEntryResponse>())!;
    }

    private async Task<(Guid UserId, HttpClient Client, WardlineApiFactory Factory)> SignedInAsync(
        ILoggerProvider? logs = null)
    {
        var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);

        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = (await created.Content.ReadFromJsonAsync<SessionResponse>())!;

        var client = (logs is null
                ? factory
                : factory.WithWebHostBuilder(builder => builder.ConfigureLogging(l => l.AddProvider(logs))))
            .CreateClient();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.SessionToken);

        return (Guid.Parse(session.UserId), client, factory);
    }

    private sealed class CapturedLogs : ILoggerProvider
    {
        private readonly List<string> _entries = [];

        public List<string> Snapshot()
        {
            lock (_entries)
            {
                return [.. _entries];
            }
        }

        public ILogger CreateLogger(string categoryName) => new Capture(this, categoryName);

        public void Dispose()
        {
        }

        private sealed class Capture(CapturedLogs owner, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

            public void Log<TState>(
                LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                lock (owner._entries)
                {
                    owner._entries.Add($"{category}: {formatter(state, exception)} {exception}");
                }
            }
        }
    }
}
