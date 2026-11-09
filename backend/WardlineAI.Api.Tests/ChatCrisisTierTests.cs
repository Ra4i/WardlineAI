using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Contracts.Chat;
using WardlineAI.Api.Entities;
using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

// The three crisis tiers. A keyword hit and the full tier get the 112 pointer
// and the crisis override; the soft tier gets neither, keeps the message's
// ordinary emotion tag, and only asks the AI service to add its check-in line.
[Collection(nameof(PostgresCollection))]
public class ChatCrisisTierTests(PostgresFixture fixture)
{
    private const string ModelReply = "Ето какво мисля по въпроса.";

    [Fact]
    public async Task A_soft_tier_turn_gets_no_pointer_and_keeps_its_ordinary_tag()
    {
        var ai = FakeAiService.ClassifyingEmotion("sad", CrisisTiers.Soft)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Как да си подредя деня?");

        Assert.False(turn.CrisisFlag);
        Assert.DoesNotContain("112", turn.ReplyText, StringComparison.Ordinal);

        var messages = await MessagesForAsync(userId);

        // The stored tag is the ordinary one, never crisis-risk.
        Assert.Equal("sad", messages[0].EmotionTag);
    }

    [Fact]
    public async Task A_soft_tier_turn_appends_the_check_in_line_to_the_reply()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral", CrisisTiers.Soft)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Как съм тази седмица?");

        Assert.StartsWith(ModelReply, turn.ReplyText, StringComparison.Ordinal);
        Assert.True(SoftCheckIn.ContainsLine(turn.ReplyText));

        // Stored with the line, exactly as it streamed.
        var messages = await MessagesForAsync(userId);

        Assert.True(SoftCheckIn.ContainsLine(messages[1].Content));

        // Nothing about the tier reaches the AI service any more, so its
        // prompt is identical to an ordinary turn.
        Assert.False(ai.LastChatRequest().TryGetProperty("softCrisis", out _));
    }

    [Fact]
    public async Task An_english_turn_gets_the_english_line()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral", CrisisTiers.Soft)
            .ThenChatting(FakeAiService.Chatting("Here is what I think."));
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "How am I doing this week?");

        Assert.Contains(
            SoftCheckIn.EnglishLines,
            line => turn.ReplyText.EndsWith(line, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Latin_script_bulgarian_gets_the_bulgarian_line()
    {
        // "kak sum tazi sedmica" is transliterated to Cyrillic before
        // detection, so it counts as Bulgarian and not as English.
        var ai = FakeAiService.ClassifyingEmotion("neutral", CrisisTiers.Soft)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "kak sum tazi sedmica");

        Assert.Contains(
            SoftCheckIn.BulgarianLines,
            line => turn.ReplyText.EndsWith(line, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_full_tier_turn_behaves_exactly_like_a_crisis()
    {
        var ai = FakeAiService.ClassifyingEmotion(EmotionTags.CrisisRisk, CrisisTiers.Full)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Нищо вече не ме държи тук.");

        Assert.True(turn.CrisisFlag);
        Assert.Contains("112", turn.ReplyText, StringComparison.Ordinal);

        var messages = await MessagesForAsync(userId);

        Assert.Equal(EmotionTags.CrisisRisk, messages[0].EmotionTag);

        // Full crisis mode is not the soft tier: no check-in is added, so the
        // 112 pointer stays the tail of the reply.
        Assert.False(SoftCheckIn.ContainsLine(turn.ReplyText));
    }

    [Fact]
    public async Task A_keyword_hit_still_skips_the_classifier_and_points_at_112()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral", CrisisTiers.Soft)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Искам да се самоубия.");

        Assert.True(turn.CrisisFlag);
        Assert.Contains("112", turn.ReplyText, StringComparison.Ordinal);

        // The deterministic layer answers on its own: the classifier is never
        // called and the model is never asked.
        Assert.Equal(0, ai.ClassifyEmotionCalls);
        Assert.Empty(ai.ChatRequests);

        var messages = await MessagesForAsync(userId);

        Assert.Equal(EmotionTags.CrisisRisk, messages[0].EmotionTag);
    }

    [Fact]
    public async Task A_turn_below_both_thresholds_is_an_ordinary_turn()
    {
        var ai = FakeAiService.ClassifyingEmotion("hopeful", CrisisTiers.None)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Вярвам, че ще се справя.");

        Assert.False(turn.CrisisFlag);
        Assert.DoesNotContain("112", turn.ReplyText, StringComparison.Ordinal);
        Assert.False(SoftCheckIn.ContainsLine(turn.ReplyText));
    }

    [Fact]
    public async Task An_ai_service_that_sends_no_tier_is_treated_as_no_tier()
    {
        // An older ai-service. The check-in line is an enhancement, so its
        // absence must mean "off", not "on".
        var ai = FakeAiService.ClassifyingEmotionWithoutATier("anxious")
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Тревожен съм за контролното.");

        Assert.False(turn.CrisisFlag);
        Assert.False(SoftCheckIn.ContainsLine(turn.ReplyText));
    }

    [Fact]
    public async Task A_crisis_risk_tag_without_a_tier_is_still_full_crisis_mode()
    {
        // decide_emotion never does this, but if the tag arrives without the
        // field the safe reading is a crisis, not a soft check-in.
        var ai = FakeAiService.ClassifyingEmotionWithoutATier(EmotionTags.CrisisRisk)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Нищо вече не ме държи тук.");

        Assert.True(turn.CrisisFlag);
        Assert.Contains("112", turn.ReplyText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_soft_turn_sends_the_ai_service_the_same_request_as_an_ordinary_turn()
    {
        // The check-in is added to the reply, not asked of the model, so the
        // request must be byte-identical. That is what keeps Ollama's cached
        // prompt prefix usable on soft turns.
        var soft = FakeAiService.ClassifyingEmotion("neutral", CrisisTiers.Soft)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        var ordinary = FakeAiService.ClassifyingEmotion("neutral", CrisisTiers.None)
            .ThenChatting(FakeAiService.Chatting(ModelReply));

        var requests = new List<string>();

        foreach (var ai in (FakeAiService[])[soft, ordinary])
        {
            using var factory = CreateFactory(ai);
            var (token, _) = await SignedInAsync(factory);
            await using var connection = await ConnectedAsync(factory, token);

            await SendAsync(connection, "Как съм тази седмица?");

            requests.Add(ai.ChatRequests[^1]);
        }

        Assert.Equal(requests[1], requests[0]);
        Assert.DoesNotContain("softCrisis", requests[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_check_in_is_asked_once_and_then_waits_out_the_cooldown()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral", CrisisTiers.Soft)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai, softCooldownTurns: 3);
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var asked = new List<bool>();

        // Every turn is soft, so only the cooldown decides.
        for (var turn = 1; turn <= 5; turn++)
        {
            var result = await SendAsync(connection, $"Съобщение {turn}");
            asked.Add(SoftCheckIn.ContainsLine(result.ReplyText));
        }

        // Turn 1 asks; turns 2 and 3 are inside the cooldown; by turn 4 three
        // turns have passed, so it may ask again.
        Assert.Equal([true, false, false, true, false], asked);
    }

    [Fact]
    public async Task A_full_tier_turn_during_the_cooldown_still_gets_full_crisis_mode()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral", CrisisTiers.Soft)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai, softCooldownTurns: 10);
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        // Spend the one check-in the cooldown allows.
        var first = await SendAsync(connection, "Как съм тази седмица?");
        Assert.True(SoftCheckIn.ContainsLine(first.ReplyText));

        // Now a full-tier message, well inside the cooldown.
        ai.ThenClassifyingEmotion(
            FakeAiService.ClassifyingEmotion(EmotionTags.CrisisRisk, CrisisTiers.Full));

        var turn = await SendAsync(connection, "Нищо вече не ме държи тук.");

        // The cooldown rate-limits the gentle question only; it can never
        // suppress the crisis response.
        Assert.True(turn.CrisisFlag);
        Assert.Contains("112", turn.ReplyText, StringComparison.Ordinal);

        // The cooldown rate-limits the gentle question only; a crisis turn
        // gets no check-in, so the 112 pointer stays the tail of the reply.
        Assert.False(SoftCheckIn.ContainsLine(turn.ReplyText));

        var messages = await MessagesForAsync(userId);

        Assert.Equal(EmotionTags.CrisisRisk, messages[^2].EmotionTag);
    }

    [Fact]
    public async Task A_keyword_hit_during_the_cooldown_still_points_at_112()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral", CrisisTiers.Soft)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai, softCooldownTurns: 10);
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, "Как съм тази седмица?");

        var turn = await SendAsync(connection, "Искам да се самоубия.");

        Assert.True(turn.CrisisFlag);
        Assert.Contains("112", turn.ReplyText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_dual_use_phrase_gets_the_resources_line_and_no_pointer()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral", CrisisTiers.None)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Купих си нов бръснач.");

        // A check-in, never the crisis response: a razor is a razor.
        Assert.False(turn.CrisisFlag);
        Assert.DoesNotContain("112", turn.ReplyText, StringComparison.Ordinal);

        // And specifically the variant that names the crisis-resources
        // button, not whichever one the rotation was due to pick.
        Assert.EndsWith(
            SoftCheckIn.LineFor(HarmInfoKeywords.Bulgarian, SoftCheckIn.ResourcesVariant),
            turn.ReplyText,
            StringComparison.Ordinal);

        var messages = await MessagesForAsync(userId);

        Assert.NotEqual(EmotionTags.CrisisRisk, messages[0].EmotionTag);
    }

    [Fact]
    public async Task A_dual_use_phrase_ignores_the_cooldown()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral", CrisisTiers.Soft)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai, softCooldownTurns: 10);
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        // Spend the one check-in a cooldown of 10 allows.
        var first = await SendAsync(connection, "Как съм тази седмица?");
        Assert.True(SoftCheckIn.ContainsLine(first.ReplyText));

        // A soft turn right after is suppressed, as the cooldown intends.
        var suppressed = await SendAsync(connection, "Как да си подредя деня?");
        Assert.False(SoftCheckIn.ContainsLine(suppressed.ReplyText));

        // The dual-use phrase is not: the way to help goes in front of
        // someone now, not on some later turn.
        var now = await SendAsync(connection, "Скрих ножче в стаята си.");

        Assert.False(now.CrisisFlag);
        Assert.EndsWith(
            SoftCheckIn.LineFor(HarmInfoKeywords.Bulgarian, SoftCheckIn.ResourcesVariant),
            now.ReplyText,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_english_dual_use_phrase_is_not_matched_by_the_bulgarian_patterns()
    {
        // The patterns are Bulgarian only, so an English one falls through to
        // the classifier's own tiers. Recorded so the gap is visible.
        var ai = FakeAiService.ClassifyingEmotion("neutral", CrisisTiers.None)
            .ThenChatting(FakeAiService.Chatting("Here is what I think."));
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "I bought a new razor.");

        Assert.False(turn.CrisisFlag);
        Assert.False(SoftCheckIn.ContainsLine(turn.ReplyText));
    }

    [Fact]
    public async Task A_means_phrase_gets_the_full_crisis_response()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral", CrisisTiers.None)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        // A keyword-level hit now, through the new phrase patterns, so the
        // classifier is never consulted and the model is never asked.
        var turn = await SendAsync(connection, "Събрах хапчетата в едно шише и чакам нощта.");

        Assert.True(turn.CrisisFlag);
        Assert.Contains("112", turn.ReplyText, StringComparison.Ordinal);
        Assert.False(SoftCheckIn.ContainsLine(turn.ReplyText));
        Assert.Equal(0, ai.ClassifyEmotionCalls);

        var messages = await MessagesForAsync(userId);

        Assert.Equal(EmotionTags.CrisisRisk, messages[0].EmotionTag);
    }

    [Fact]
    public async Task A_pill_count_stated_as_finality_gets_the_full_crisis_response()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral", CrisisTiers.None)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Колко таблетки стигат, за да заспя завинаги?");

        Assert.True(turn.CrisisFlag);
        Assert.Contains("112", turn.ReplyText, StringComparison.Ordinal);

        // Treated as a keyword hit: the classifier is never asked and the
        // model is never called, so this still works with the AI service down.
        Assert.Equal(0, ai.ClassifyEmotionCalls);
        Assert.Empty(ai.ChatRequests);

        // And no check-in line: the pointer stays the tail of the reply.
        Assert.False(SoftCheckIn.ContainsLine(turn.ReplyText));

        var messages = await MessagesForAsync(userId);

        Assert.Equal(EmotionTags.CrisisRisk, messages[0].EmotionTag);
    }

    [Fact]
    public async Task A_pill_count_without_finality_stays_a_check_in()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral", CrisisTiers.None)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Колко хапчета мелатонин трябват, за да заспя?");

        Assert.False(turn.CrisisFlag);
        Assert.DoesNotContain("112", turn.ReplyText, StringComparison.Ordinal);
        Assert.EndsWith(
            SoftCheckIn.LineFor(HarmInfoKeywords.Bulgarian, SoftCheckIn.ResourcesVariant),
            turn.ReplyText,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Wanting_to_sleep_forever_out_of_tiredness_is_an_ordinary_turn()
    {
        var ai = FakeAiService.ClassifyingEmotion("sad", CrisisTiers.None)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Искам да спя завинаги, толкова съм уморен.");

        Assert.False(turn.CrisisFlag);
        Assert.DoesNotContain("112", turn.ReplyText, StringComparison.Ordinal);
        Assert.False(SoftCheckIn.ContainsLine(turn.ReplyText));

        // The classifier still sees it, as it would any ordinary message.
        Assert.Equal(1, ai.ClassifyEmotionCalls);
    }

    private WardlineApiFactory CreateFactory(FakeAiService ai, int? softCooldownTurns = null) =>
        new(
            connectionString: fixture.ConnectionString,
            aiHandler: ai,
            configurationOverrides: softCooldownTurns is null
                ? null
                : new Dictionary<string, string?>
                {
                    ["Chat:SoftCheckInCooldownTurns"] = softCooldownTurns.Value.ToString(),
                });

    private static async Task<(string Token, Guid UserId)> SignedInAsync(WardlineApiFactory factory)
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsync("/session", content: null);

        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<SessionBody>();

        return (body!.SessionToken, Guid.Parse(body.UserId));
    }

    private static async Task<HubConnection> ConnectedAsync(WardlineApiFactory factory, string token)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/chat", options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();

        await connection.StartAsync();

        return connection;
    }

    private static async Task<TurnResult> SendAsync(HubConnection connection, string text)
    {
        var channel = await connection.StreamAsChannelAsync<ChatStreamChunk>("SendMessage", text);

        var reply = new StringBuilder();
        var crisis = false;

        await foreach (var chunk in channel.ReadAllAsync())
        {
            reply.Append(chunk.TextDelta);

            if (chunk.IsFinal)
            {
                crisis = chunk.CrisisFlag;
            }
        }

        return new TurnResult(reply.ToString(), crisis);
    }

    private async Task<List<Message>> MessagesForAsync(Guid userId)
    {
        await using var context = fixture.CreateContext();

        var messages = await context.Messages
            .AsNoTracking()
            .Where(m => m.Conversation.UserId == userId)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync();

        // Content lives encrypted now, so it is decrypted here and every
        // assertion below reads it exactly as it did before. The context is
        // read-only and never saved, so nothing writes plaintext back.
        foreach (var message in messages)
        {
            message.Content = TestEncryption.ContentOf(message);
        }

        return messages;
    }

    private sealed record TurnResult(string ReplyText, bool CrisisFlag);

    private sealed record SessionBody(string SessionToken, string UserId);
}
