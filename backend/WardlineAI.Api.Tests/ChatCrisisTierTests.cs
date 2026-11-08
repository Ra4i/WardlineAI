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
    public async Task A_soft_tier_turn_asks_the_ai_service_for_the_check_in_line()
    {
        var ai = FakeAiService.ClassifyingEmotion("neutral", CrisisTiers.Soft)
            .ThenChatting(FakeAiService.Chatting(ModelReply));
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, "Как съм тази седмица?");

        var request = ai.LastChatRequest();

        Assert.True(request.GetProperty("softCrisis").GetBoolean());
        Assert.Equal("neutral", request.GetProperty("emotionTag").GetString());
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

        // Full crisis mode is not the soft tier: no check-in line is asked for.
        Assert.False(ai.LastChatRequest().GetProperty("softCrisis").GetBoolean());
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
        Assert.False(ai.LastChatRequest().GetProperty("softCrisis").GetBoolean());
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
        Assert.False(ai.LastChatRequest().GetProperty("softCrisis").GetBoolean());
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
            await SendAsync(connection, $"Съобщение {turn}");
            asked.Add(ai.LastChatRequest().GetProperty("softCrisis").GetBoolean());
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
        await SendAsync(connection, "Как съм тази седмица?");
        Assert.True(ai.LastChatRequest().GetProperty("softCrisis").GetBoolean());

        // Now a full-tier message, well inside the cooldown.
        ai.ThenClassifyingEmotion(
            FakeAiService.ClassifyingEmotion(EmotionTags.CrisisRisk, CrisisTiers.Full));

        var turn = await SendAsync(connection, "Нищо вече не ме държи тук.");

        // The cooldown rate-limits the gentle question only; it can never
        // suppress the crisis response.
        Assert.True(turn.CrisisFlag);
        Assert.Contains("112", turn.ReplyText, StringComparison.Ordinal);
        Assert.False(ai.LastChatRequest().GetProperty("softCrisis").GetBoolean());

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

        return await context.Messages
            .AsNoTracking()
            .Where(m => m.Conversation.UserId == userId)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync();
    }

    private sealed record TurnResult(string ReplyText, bool CrisisFlag);

    private sealed record SessionBody(string SessionToken, string UserId);
}
