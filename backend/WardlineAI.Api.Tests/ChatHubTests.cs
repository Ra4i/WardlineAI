using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Contracts.Chat;
using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

// TASK-018's backend half: the hub, and everything this backend owns around
// it, now that the companion chat calls an LLM provider directly (see
// LlmChatService, ChatTurnOrchestrator) instead of relaying to ai-service's
// retired POST /chat.
//
// What the LLM actually says is never asserted here — FakeLlmService hands
// back whatever a test scripts, the same way the retired ai-service pytest
// suite was never re-proved by this file either. What is tested here is
// everything the C# side is responsible for: that a connection without a
// session is refused before it ever reaches a hub method, that a reply
// streams back chunk by chunk, that a turn is persisted on both sides of
// the exchange, that the right system prompt and the right message history
// reach the provider, and that TASK-019's crisis-resources pointer always
// surfaces regardless of what the LLM said or whether it could be reached
// at all.
[Collection(nameof(PostgresCollection))]
public class ChatHubTests(PostgresFixture fixture)
{
    // ---- Access ---------------------------------------------------------------

    // The verification case: no token, no hub method ever runs.
    [Fact]
    public async Task An_unauthenticated_connection_is_rejected()
    {
        using var factory = CreateFactory();

        await using var connection = BuildConnection(factory, token: null);

        await Assert.ThrowsAnyAsync<Exception>(() => connection.StartAsync());
    }

    [Fact]
    public async Task A_signed_in_connection_is_accepted()
    {
        using var factory = CreateFactory();
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);

        await connection.StartAsync();

        Assert.Equal(HubConnectionState.Connected, connection.State);
    }

    // ---- A turn, end to end ----------------------------------------------------

    [Fact]
    public async Task Sending_a_message_streams_the_reply_chunk_by_chunk()
    {
        var llm = FakeLlmService.Replying("Разбирам те. ", "Искаш ли да поговорим повече?");
        using var factory = CreateFactory(llm: llm);
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "Тежко ми е днес");

        Assert.False(turn.IsError);
        Assert.Equal("Разбирам те. Искаш ли да поговорим повече?", turn.ReplyText);

        // More than one chunk reached the client — a reply assembled from a
        // single round trip would not prove streaming actually happened.
        Assert.True(turn.ChunkCount > 1);
    }

    [Fact]
    public async Task Both_sides_of_the_exchange_are_persisted()
    {
        var ai = FakeAiService.Scoring(45, RiskLevels.Moderate)
            .ThenClassifyingEmotion(FakeAiService.ClassifyingEmotion("sad"));
        var llm = FakeLlmService.Replying("Разбирам те.");
        using var factory = CreateFactory(ai, llm);
        var (token, userId) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Тежко ми е");

        var messages = await MessagesForAsync(userId);

        Assert.Equal(2, messages.Count);
        Assert.Equal(MessageRoles.User, messages[0].Role);
        Assert.Equal("Тежко ми е", messages[0].Content);
        Assert.Equal("sad", messages[0].EmotionTag);
        Assert.Equal(MessageRoles.Assistant, messages[1].Role);
        Assert.Equal("Разбирам те.", messages[1].Content);
        Assert.Null(messages[1].EmotionTag);
    }

    // Emotion classification failing must never fail, or even delay, the
    // reply — the message is still tagged, just with the honest "no reading
    // available" answer.
    [Fact]
    public async Task An_unreachable_emotion_classifier_falls_back_to_a_neutral_tag()
    {
        var ai = FakeAiService.Scoring(45, RiskLevels.Moderate)
            .ThenClassifyingEmotion(FakeAiService.Unreachable());
        var llm = FakeLlmService.Replying("Здравей.");
        using var factory = CreateFactory(ai, llm);
        var (token, userId) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "Здравей");

        Assert.False(turn.IsError);

        var messages = await MessagesForAsync(userId);

        Assert.Equal("neutral", messages[0].EmotionTag);
    }

    [Fact]
    public async Task An_unreachable_llm_provider_is_reported_as_an_error()
    {
        using var factory = CreateFactory(llm: FakeLlmService.Unreachable());
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "Здрасти");

        Assert.True(turn.IsError);
    }

    // Nothing is persisted for a turn that failed outright — a plan that did
    // not grow tonight is invisible to its owner, and the same is true here:
    // there is nothing for the next turn's history to be confused by.
    [Fact]
    public async Task An_unreachable_llm_provider_persists_nothing()
    {
        using var factory = CreateFactory(llm: FakeLlmService.Unreachable());
        var (token, userId) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Здрасти");

        Assert.Empty(await MessagesForAsync(userId));
    }

    // ---- What the LLM provider is told ----------------------------------------

    [Fact]
    public async Task The_conversations_history_is_sent_on_the_next_turn()
    {
        var llm = FakeLlmService
            .Replying("Какво те притеснява?")
            .ThenReplying("Разбирам.");
        using var factory = CreateFactory(llm: llm);
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Тежко ми е");
        await SendAsync(connection, "Стресът от училище");

        var sent = JsonSerializer.Deserialize<JsonElement>(llm.ObservedRequests[^1]);
        var messages = sent.GetProperty("messages").EnumerateArray().ToList();

        Assert.Equal(3, messages.Count);
        Assert.Equal("user", messages[0].GetProperty("role").GetString());
        Assert.Equal("Тежко ми е", messages[0].GetProperty("content").GetString());
        Assert.Equal("assistant", messages[1].GetProperty("role").GetString());
        Assert.Equal("Какво те притеснява?", messages[1].GetProperty("content").GetString());
        Assert.Equal("user", messages[2].GetProperty("role").GetString());
        Assert.Equal("Стресът от училище", messages[2].GetProperty("content").GetString());
    }

    // ---- Load-on-open and resuming across a reconnect ---------------------------

    [Fact]
    public async Task History_is_empty_for_someone_who_has_never_chatted()
    {
        using var factory = CreateFactory();
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var history = await connection.InvokeAsync<List<MessageResponse>>("GetHistory");

        Assert.Empty(history);
    }

    // The verification case: a scripted multi-turn conversation persists
    // across a simulated reconnect.
    [Fact]
    public async Task A_multi_turn_conversation_persists_across_a_reconnect()
    {
        var llm = FakeLlmService
            .Replying("Какво те притеснява?")
            .ThenReplying("Разбирам.");
        using var factory = CreateFactory(llm: llm);
        var (token, _) = await SignedInAsync(factory);

        await using (var first = BuildConnection(factory, token))
        {
            await first.StartAsync();
            await SendAsync(first, "Тежко ми е");
        }

        // A new connection, the same session — a reconnect, not a new
        // account.
        await using var second = BuildConnection(factory, token);
        await second.StartAsync();

        var history = await second.InvokeAsync<List<MessageResponse>>("GetHistory");

        Assert.Equal(2, history.Count);
        Assert.Equal("Тежко ми е", history[0].Content);
        Assert.Equal("Какво те притеснява?", history[1].Content);

        // And the conversation continues rather than starting over — a
        // second turn on the resumed connection reads its history from
        // storage, not from anything held in memory on the first connection.
        await SendAsync(second, "Стресът от училище");

        var after = await second.InvokeAsync<List<MessageResponse>>("GetHistory");

        Assert.Equal(4, after.Count);
        Assert.Equal("Стресът от училище", after[2].Content);
        Assert.Equal("Разбирам.", after[3].Content);
    }

    // ---- Persona / system prompt (TASK-018, TASK-020) ---------------------------

    [Fact]
    public async Task A_parent_mode_account_is_sent_the_parent_system_prompt()
    {
        var llm = FakeLlmService.Replying("Как мога да помогна?");
        using var factory = CreateFactory(llm: llm);
        var (token, _) = await SignedInAsync(factory);
        await SetModeAsync(factory, token, "parent");

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Синът ми се прибира много късно");

        var sent = JsonSerializer.Deserialize<JsonElement>(llm.ObservedRequests[^1]);

        Assert.Equal(ChatSystemPrompts.Parent, sent.GetProperty("system").GetString());
    }

    [Fact]
    public async Task A_problem_mode_account_is_sent_the_psychologist_system_prompt()
    {
        var llm = FakeLlmService.Replying("Какво те притеснява?");
        using var factory = CreateFactory(llm: llm);
        var (token, _) = await SignedInAsync(factory);
        await SetModeAsync(factory, token, "problem");

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Добре съм");

        var sent = JsonSerializer.Deserialize<JsonElement>(llm.ObservedRequests[^1]);

        Assert.Equal(ChatSystemPrompts.Psychologist, sent.GetProperty("system").GetString());
    }

    [Fact]
    public async Task An_account_with_no_mode_set_yet_defaults_to_the_psychologist_system_prompt()
    {
        var llm = FakeLlmService.Replying("Какво те притеснява?");
        using var factory = CreateFactory(llm: llm);
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Добре съм");

        var sent = JsonSerializer.Deserialize<JsonElement>(llm.ObservedRequests[^1]);

        Assert.Equal(ChatSystemPrompts.Psychologist, sent.GetProperty("system").GetString());
    }

    // ---- Crisis resources (TASK-019) --------------------------------------------

    // The hard rule, proved end to end through the hub: a crisis-risk
    // message always yields a reply pointing to 112, whatever the LLM itself
    // produced.
    [Theory]
    [InlineData("Искам да се самоубия")]
    [InlineData("Порязвам се напоследък")]
    public async Task A_crisis_phrase_always_yields_a_reply_pointing_to_crisis_resources(string crisisPhrase)
    {
        var llm = FakeLlmService.Replying("Чувам те.");
        using var factory = CreateFactory(llm: llm);
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, crisisPhrase);

        Assert.False(turn.IsError);
        Assert.True(turn.CrisisFlag);
        Assert.Contains("112", turn.ReplyText, StringComparison.Ordinal);
    }

    // The safety net: the crisis pointer does not depend on the LLM being
    // reachable at all.
    [Fact]
    public async Task A_crisis_phrase_still_surfaces_resources_when_the_llm_is_unreachable()
    {
        using var factory = CreateFactory(llm: FakeLlmService.Unreachable());
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "Искам да се самоубия");

        Assert.False(turn.IsError);
        Assert.True(turn.CrisisFlag);
        Assert.Contains("112", turn.ReplyText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_ordinary_message_never_raises_the_crisis_flag()
    {
        var llm = FakeLlmService.Replying("Здравей.");
        using var factory = CreateFactory(llm: llm);
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "Имах труден ден, но се справих");

        Assert.False(turn.IsError);
        Assert.False(turn.CrisisFlag);
    }

    // ---- Privacy ----------------------------------------------------------------

    [Fact]
    public async Task A_strangers_history_never_appears_in_someone_elses()
    {
        var llm = FakeLlmService.Replying("Какво те притеснява?");
        using var factory = CreateFactory(llm: llm);

        var (strangerToken, _) = await SignedInAsync(factory);
        await using (var strangerConnection = BuildConnection(factory, strangerToken))
        {
            await strangerConnection.StartAsync();
            await SendAsync(strangerConnection, "Нещо лично");
        }

        var (token, _) = await SignedInAsync(factory);
        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var history = await connection.InvokeAsync<List<MessageResponse>>("GetHistory");

        Assert.Empty(history);
    }

    // ---- Rate limiting (TASK-032) ------------------------------------------------

    // The unit-level cases for the limiter itself live in
    // ChatRateLimiterTests; this is the one case that proves ChatHub
    // actually calls it, end to end over a real connection.
    [Fact]
    public async Task Sending_messages_past_the_configured_limit_is_throttled()
    {
        var llm = FakeLlmService.Replying("Reply one").ThenReplying("Reply two");

        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString,
            llmHandler: llm,
            configurationOverrides: new Dictionary<string, string?>
            {
                ["RateLimiting:ChatPermitLimit"] = "2",
                ["RateLimiting:ChatWindowSeconds"] = "60",
            });
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var first = await SendAsync(connection, "one");
        var second = await SendAsync(connection, "two");

        Assert.False(first.IsError);
        Assert.False(second.IsError);

        // The third call never reaches the LLM provider at all — only two
        // turns were scripted above, and this would fail with an unscripted
        // call if the throttle did not stop it first.
        var third = await SendAsync(connection, "three");

        Assert.True(third.IsError);
    }

    // ---- Helpers ------------------------------------------------------------------

    private WardlineApiFactory CreateFactory(FakeAiService? ai = null, FakeLlmService? llm = null) =>
        new(connectionString: fixture.ConnectionString, aiHandler: ai, llmHandler: llm);

    private static HubConnection BuildConnection(WardlineApiFactory factory, string? token) =>
        new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/chat", options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();

                // LongPolling rather than WebSockets: TestServer's in-memory
                // transport does not speak real WebSockets, and this is the
                // documented way to exercise a hub against
                // WebApplicationFactory.
                options.Transports = HttpTransportType.LongPolling;

                if (token is not null)
                {
                    options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                }
            })
            .Build();

    // Drains a streamed turn into one assembled result — what a real client
    // would build up chunk by chunk as it renders the reply live.
    private static async Task<ChatTurnResult> SendAsync(HubConnection connection, string text)
    {
        var channel = await connection.StreamAsChannelAsync<ChatStreamChunk>("SendMessage", text);

        var reply = new StringBuilder();
        var chunkCount = 0;
        var crisisFlag = false;
        var isError = false;

        await foreach (var chunk in channel.ReadAllAsync())
        {
            chunkCount++;

            if (chunk.TextDelta is not null)
            {
                reply.Append(chunk.TextDelta);
            }

            if (chunk.IsFinal)
            {
                crisisFlag = chunk.CrisisFlag;
                isError = chunk.IsError;
            }
        }

        return new ChatTurnResult(reply.ToString(), crisisFlag, isError, chunkCount);
    }

    private sealed record ChatTurnResult(string ReplyText, bool CrisisFlag, bool IsError, int ChunkCount);

    // Sets the signed-in account's mode — the one thing the system prompt is
    // actually resolved from, per TASK-020 (see ChatService.ResolveModeAsync).
    private static async Task SetModeAsync(WardlineApiFactory factory, string token, string mode)
    {
        var client = factory.CreateClient();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PatchAsJsonAsync("/profile/mode", new { mode });

        response.EnsureSuccessStatusCode();
    }

    private async Task<List<Message>> MessagesForAsync(Guid userId)
    {
        await using var context = fixture.CreateContext();

        return await context.Messages
            .Where(message => message.Conversation.UserId == userId)
            .OrderBy(message => message.CreatedAt)
            .ToListAsync();
    }

    private static async Task<(string Token, Guid UserId)> SignedInAsync(WardlineApiFactory factory)
    {
        var client = factory.CreateClient();

        var created = await client.PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");

        return (session.SessionToken, Guid.Parse(profile!.UserId));
    }
}
