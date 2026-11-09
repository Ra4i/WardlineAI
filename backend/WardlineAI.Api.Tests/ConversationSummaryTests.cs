using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WardlineAI.Api.Services.Chat;
using static WardlineAI.Api.Tests.ChatHubHarness;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class ConversationSummaryTests(PostgresFixture fixture)
{
    // A window of 4 and a threshold of 3: summarizing starts once 4 messages
    // have fallen out of the window.
    private static readonly Dictionary<string, string?> SmallWindow = new()
    {
        ["Chat:HistoryWindow"] = "4",
        ["Chat:SummarizeThreshold"] = "3",
    };

    private static readonly DateTimeOffset Start = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Nothing_is_summarized_until_more_than_the_threshold_has_left_the_window()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral").ThenSummarizing(FakeAiService.Summarizing("Резюме."));
        using var factory = CreateFactory(ai, SmallWindow);
        var conversationId = await SeedConversationAsync(messages: 7);

        Assert.False(await SummarizeAsync(factory, conversationId));
        Assert.Empty(ai.SummarizeRequests);
    }

    [Fact]
    public async Task Past_the_threshold_the_oldest_messages_are_folded_into_the_summary()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral")
            .ThenSummarizing(FakeAiService.Summarizing("Кучето на потребителя е Рекс."));
        using var factory = CreateFactory(ai, SmallWindow);
        var conversationId = await SeedConversationAsync(messages: 8);

        Assert.True(await SummarizeAsync(factory, conversationId));

        var request = ai.LastSummarizeRequest();
        Assert.Equal(System.Text.Json.JsonValueKind.Null, request.GetProperty("previousSummary").ValueKind);
        Assert.Equal(
            ["Съобщение 0", "Съобщение 1", "Съобщение 2", "Съобщение 3"],
            request.GetProperty("messages").EnumerateArray().Select(m => m.GetProperty("content").GetString()));
        Assert.Equal(
            ["user", "assistant", "user", "assistant"],
            request.GetProperty("messages").EnumerateArray().Select(m => m.GetProperty("role").GetString()));

        var conversation = await ConversationAsync(conversationId);
        Assert.Equal("Кучето на потребителя е Рекс.", TestEncryption.SummaryOf(conversation));
        Assert.Equal(Start.AddMinutes(3), conversation.SummaryUpTo);
    }

    [Fact]
    public async Task The_previous_summary_is_folded_forward_and_nothing_is_sent_twice()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral").ThenSummarizing(FakeAiService.Summarizing("Първо резюме."));
        using var factory = CreateFactory(ai, SmallWindow);
        var conversationId = await SeedConversationAsync(messages: 8);
        await SummarizeAsync(factory, conversationId);

        await AddMessagesAsync(conversationId, from: 8, count: 4);
        ai.ThenSummarizing(FakeAiService.Summarizing("Второ резюме."));

        Assert.True(await SummarizeAsync(factory, conversationId));

        var request = ai.LastSummarizeRequest();
        Assert.Equal("Първо резюме.", request.GetProperty("previousSummary").GetString());
        Assert.Equal(
            ["Съобщение 4", "Съобщение 5", "Съобщение 6", "Съобщение 7"],
            request.GetProperty("messages").EnumerateArray().Select(m => m.GetProperty("content").GetString()));
        Assert.Equal("Второ резюме.", TestEncryption.SummaryOf(await ConversationAsync(conversationId)));
    }

    [Fact]
    public async Task A_failed_summary_changes_nothing_and_the_next_check_tries_again()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral").ThenSummarizing(FakeAiService.Failing());
        using var factory = CreateFactory(ai, SmallWindow);
        var conversationId = await SeedConversationAsync(messages: 8);

        Assert.False(await SummarizeAsync(factory, conversationId));

        var untouched = await ConversationAsync(conversationId);
        Assert.Null(TestEncryption.SummaryOf(untouched));
        Assert.Null(untouched.SummaryUpTo);

        ai.ThenSummarizing(FakeAiService.Summarizing("Резюме."));

        Assert.True(await SummarizeAsync(factory, conversationId));
        Assert.Equal(2, ai.SummarizeRequests.Count);
    }

    [Fact]
    public async Task A_batch_cut_by_the_character_cap_ends_on_a_reply_not_a_question()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral").ThenSummarizing(FakeAiService.Summarizing("Резюме."));
        using var factory = CreateFactory(ai, With(SmallWindow, ("Chat:SummarizeMaxChars", "1000")));
        var conversationId = await SeedConversationAsync(messages: 8, padTo: 300);

        Assert.True(await SummarizeAsync(factory, conversationId));

        // m0..m2 fit 1,000 characters, but m2 is a question: it waits, with
        // its answer, for the next batch.
        Assert.Equal(
            ["user", "assistant"],
            ai.LastSummarizeRequest().GetProperty("messages").EnumerateArray().Select(m => m.GetProperty("role").GetString()));
        Assert.Equal(Start.AddMinutes(1), (await ConversationAsync(conversationId)).SummaryUpTo);
    }

    [Fact]
    public async Task A_rejected_summary_never_moves_SummaryUpTo_and_its_messages_stay_in_the_prompt()
    {
        // What the AI service answers when the model's reply is not a summary.
        var ai = FakeAiService.ClassifyingEmotion("neutral")
            .ThenChatting(FakeAiService.Chatting("Добре."))
            .ThenSummarizing(FakeAiService.Failing(HttpStatusCode.BadGateway));
        using var factory = CreateFactory(ai, TurnByTurn());
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        for (var turn = 1; turn <= 3; turn++)
        {
            await SendAsync(connection, $"Съобщение {turn}");
        }

        await UntilAsync(() => ai.SummarizeRequests.Count > 0);

        await SendAsync(connection, "Съобщение 4");

        await using (var context = fixture.CreateContext())
        {
            var conversation = await context.Conversations.AsNoTracking().SingleAsync(c => c.UserId == userId);
            Assert.Null(TestEncryption.SummaryOf(conversation));
            Assert.Null(conversation.SummaryUpTo);
        }

        // The window is 2, but nothing is summarized, so the first message still goes.
        var sent = ai.LastChatRequest().GetProperty("messages").EnumerateArray()
            .Select(m => m.GetProperty("content").GetString()).ToList();
        Assert.Equal("Съобщение 1", sent[0]);
        Assert.Equal("Съобщение 4", sent[^1]);
    }

    [Fact]
    public async Task Retries_stop_after_the_maximum_number_of_failures_in_a_row()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral").ThenSummarizing(FakeAiService.Failing());
        using var factory = CreateFactory(ai, With(SmallWindow, ("Chat:SummarizeMaxAttempts", "2")));
        var conversationId = await SeedConversationAsync(messages: 8);

        for (var check = 1; check <= 4; check++)
        {
            Assert.False(await SummarizeAsync(factory, conversationId));
        }

        Assert.Equal(2, ai.SummarizeRequests.Count);
        Assert.Null((await ConversationAsync(conversationId)).SummaryUpTo);
    }

    [Fact]
    public async Task A_stored_summary_resets_the_count_of_failures()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral").ThenSummarizing(FakeAiService.Failing());
        using var factory = CreateFactory(ai, With(SmallWindow, ("Chat:SummarizeMaxAttempts", "2")));
        var conversationId = await SeedConversationAsync(messages: 8);

        Assert.False(await SummarizeAsync(factory, conversationId));
        ai.ThenSummarizing(FakeAiService.Summarizing("Резюме."));
        Assert.True(await SummarizeAsync(factory, conversationId));

        await AddMessagesAsync(conversationId, from: 8, count: 4);
        ai.ThenSummarizing(FakeAiService.Failing());

        // One failure before the success no longer counts: two more are allowed.
        Assert.False(await SummarizeAsync(factory, conversationId));
        Assert.False(await SummarizeAsync(factory, conversationId));
        Assert.False(await SummarizeAsync(factory, conversationId));
        Assert.Equal(4, ai.SummarizeRequests.Count);
    }

    [Fact]
    public async Task A_failing_summarize_never_fails_a_chat_turn()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral")
            .ThenChatting(FakeAiService.Chatting("Добре."))
            .ThenSummarizing(FakeAiService.Failing());
        using var factory = CreateFactory(ai, TurnByTurn());
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        for (var turn = 1; turn <= 3; turn++)
        {
            Assert.False((await SendAsync(connection, $"Съобщение {turn}")).IsError);
        }

        await UntilAsync(() => ai.SummarizeRequests.Count > 0);

        var after = await SendAsync(connection, "Още едно");

        Assert.False(after.IsError);
        Assert.Equal("Добре.", after.ReplyText);
    }

    [Fact]
    public async Task Summaries_are_made_in_the_background_after_the_reply()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral")
            .ThenChatting(FakeAiService.Chatting("Добре."))
            .ThenSummarizing(FakeAiService.Summarizing("Говорихме за Рекс."));
        using var factory = CreateFactory(ai, TurnByTurn());
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        for (var turn = 1; turn <= 3; turn++)
        {
            await SendAsync(connection, $"Съобщение {turn}");
        }

        await UntilAsync(async () =>
        {
            await using var context = fixture.CreateContext();
            // Decrypted in memory: the summary is ciphertext in the database,
            // so it cannot be compared in SQL any more.
            var conversations = await context.Conversations
                .AsNoTracking()
                .Where(c => c.UserId == userId)
                .ToListAsync();

            return conversations.Any(c =>
                TestEncryption.SummaryOf(c) == "Говорихме за Рекс.");
        });

        await SendAsync(connection, "Какво помниш?");

        Assert.Equal("Говорихме за Рекс.", ai.LastChatRequest().GetProperty("summary").GetString());
    }

    // A window of 2 and a threshold of 1: from the second turn on, more than
    // one message sits outside the window, so every turn's check is due.
    private static Dictionary<string, string?> TurnByTurn() => new()
    {
        ["Chat:SummariesEnabled"] = "true",
        ["Chat:HistoryWindow"] = "2",
        ["Chat:SummarizeThreshold"] = "1",
    };

    private static Dictionary<string, string?> With(
        Dictionary<string, string?> settings, params (string Key, string Value)[] extra)
    {
        var combined = new Dictionary<string, string?>(settings);

        foreach (var (key, value) in extra)
        {
            combined[key] = value;
        }

        return combined;
    }

    private WardlineApiFactory CreateFactory(FakeAiService ai, Dictionary<string, string?> overrides) =>
        new(connectionString: fixture.ConnectionString, aiHandler: ai, configurationOverrides: overrides);

    private static async Task<bool> SummarizeAsync(WardlineApiFactory factory, Guid conversationId)
    {
        using var scope = factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<ConversationSummaryService>()
            .SummarizeIfDueAsync(conversationId, CancellationToken.None);
    }

    private async Task<Guid> SeedConversationAsync(int messages, int padTo = 0)
    {
        await using var context = fixture.CreateContext();

        var user = new User { Mode = UserMode.Problem };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        var conversation = new Conversation { UserId = user.Id, Mode = UserMode.Problem, StartedAt = Start };
        context.Conversations.Add(conversation);
        await context.SaveChangesAsync();

        await AddMessagesAsync(conversation.Id, from: 0, count: messages, padTo);

        return conversation.Id;
    }

    // padTo lengthens each message to that many characters, for the
    // character cap on a batch.
    private async Task AddMessagesAsync(Guid conversationId, int from, int count, int padTo = 0)
    {
        await using var context = fixture.CreateContext();

        for (var i = from; i < from + count; i++)
        {
            context.Messages.Add(new Message
            {
                ConversationId = conversationId,
                Role = i % 2 == 0 ? MessageRoles.User : MessageRoles.Assistant,
                Content = $"Съобщение {i}".PadRight(padTo, '.'),
                CreatedAt = Start.AddMinutes(i),
            });
        }

        await context.SaveChangesAsync();
    }

    private async Task<Conversation> ConversationAsync(Guid conversationId)
    {
        await using var context = fixture.CreateContext();

        return await context.Conversations.AsNoTracking().SingleAsync(c => c.Id == conversationId);
    }

    private static Task UntilAsync(Func<bool> condition) => UntilAsync(() => Task.FromResult(condition()));

    private static async Task UntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);

        while (!await condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The background summary did not run in time.");
            await Task.Delay(50);
        }
    }
}
