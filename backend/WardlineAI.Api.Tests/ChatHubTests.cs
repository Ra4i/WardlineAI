using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Contracts.Chat;
using WardlineAI.Api.Entities.Chat;

namespace WardlineAI.Api.Tests;

// TASK-018's backend half: the hub, and everything this backend owns around
// it.
//
// What a given node says or which options it offers is not this suite's
// job — app/chat_flow.py's own pytest suite proves the flow data itself.
// What is tested here is everything the C# side is responsible for: that a
// connection without a session is refused before it ever reaches a hub
// method, that a turn is persisted on both sides of the exchange, that
// current_node_id round-trips through storage rather than living only in
// memory, and that a conversation survives a reconnect exactly as
// "resumable across sessions" requires.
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
    public async Task Sending_an_option_returns_the_ai_services_reply_and_its_options()
    {
        var ai = FakeAiService.ChattingTurn(
            "Какво те кара да посегнеш към наркотиците?",
            "reason_check",
            [("reason_stress", "Стресът"), ("reason_other", "Нещо друго")]);
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "Добре съм", "mood_ok");

        Assert.False(turn.IsError);
        Assert.Equal("Какво те кара да посегнеш към наркотиците?", turn.ReplyText);
        Assert.Equal(["reason_stress", "reason_other"], turn.Options.Select(option => option.Id));
    }

    [Fact]
    public async Task Both_sides_of_the_exchange_are_persisted()
    {
        var ai = FakeAiService.ChattingTurn("Разбирам те.", "worry_check");
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Тежко ми е", "mood_bad");

        var messages = await MessagesForAsync(userId);

        Assert.Equal(2, messages.Count);
        Assert.Equal(MessageRoles.User, messages[0].Role);
        Assert.Equal("Тежко ми е", messages[0].Content);
        Assert.Equal(MessageRoles.Assistant, messages[1].Role);
        Assert.Equal("Разбирам те.", messages[1].Content);
    }

    [Fact]
    public async Task Sending_an_option_id_does_not_forward_it_as_free_text()
    {
        var ai = FakeAiService.ChattingTurn("Какво те кара да посегнеш към наркотиците?", "reason_check");
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Добре съм", "mood_ok");

        var sent = JsonSerializer.Deserialize<JsonElement>(ai.ChatRequests[^1]);

        Assert.Equal("mood_ok", sent.GetProperty("option_id").GetString());
        Assert.True(sent.GetProperty("free_text").ValueKind is JsonValueKind.Null);
    }

    [Fact]
    public async Task Free_text_with_no_option_id_is_forwarded_as_free_text()
    {
        var ai = FakeAiService.ChattingTurn("Чувам те.", "mood_check");
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Нещо ме притеснява днес", optionId: null);

        var sent = JsonSerializer.Deserialize<JsonElement>(ai.ChatRequests[^1]);

        Assert.Equal("Нещо ме притеснява днес", sent.GetProperty("free_text").GetString());
        Assert.True(sent.GetProperty("option_id").ValueKind is JsonValueKind.Null);
    }

    [Fact]
    public async Task An_unreachable_ai_service_is_reported_as_an_error()
    {
        using var factory = CreateFactory(FakeAiService.Unreachable());
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "Здрасти", optionId: null);

        Assert.True(turn.IsError);
    }

    // ---- current_node_id -------------------------------------------------------

    [Fact]
    public async Task The_first_turn_is_sent_with_no_current_node_id()
    {
        var ai = FakeAiService.ChattingTurn("Какво те кара да посегнеш към наркотиците?", "reason_check");
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Добре съм", "mood_ok");

        var sent = JsonSerializer.Deserialize<JsonElement>(ai.ChatRequests[^1]);

        Assert.True(sent.GetProperty("current_node_id").ValueKind is JsonValueKind.Null);
    }

    [Fact]
    public async Task Current_node_id_is_stored_and_sent_on_the_next_turn()
    {
        var ai = FakeAiService
            .ChattingTurn("Какво те кара да посегнеш към наркотиците?", "reason_check")
            .ThenChattingTurn("Какво най-много те тревожи?", "worry_check");
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Добре съм", "mood_ok");
        await SendAsync(connection, "Стресът", "reason_stress");

        var second = JsonSerializer.Deserialize<JsonElement>(ai.ChatRequests[^1]);

        Assert.Equal("reason_check", second.GetProperty("current_node_id").GetString());

        await using var context = fixture.CreateContext();
        var conversation = await context.Conversations.SingleAsync(c => c.UserId == userId);

        Assert.Equal("worry_check", conversation.CurrentNodeId);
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
        var ai = FakeAiService
            .ChattingTurn("Какво те кара да посегнеш към наркотиците?", "reason_check")
            .ThenChattingTurn("Какво най-много те тревожи?", "worry_check");
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);

        await using (var first = BuildConnection(factory, token))
        {
            await first.StartAsync();
            await SendAsync(first, "Добре съм", "mood_ok");
        }

        // A new connection, the same session — a reconnect, not a new
        // account.
        await using var second = BuildConnection(factory, token);
        await second.StartAsync();

        var history = await second.InvokeAsync<List<MessageResponse>>("GetHistory");

        Assert.Equal(2, history.Count);
        Assert.Equal("Добре съм", history[0].Content);
        Assert.Equal("Какво те кара да посегнеш към наркотиците?", history[1].Content);

        // And the conversation continues rather than starting over — a
        // second turn on the resumed connection reads current_node_id from
        // storage, not from anything held in memory on the first connection.
        await SendAsync(second, "Стресът", "reason_stress");

        var after = await second.InvokeAsync<List<MessageResponse>>("GetHistory");

        Assert.Equal(4, after.Count);
        Assert.Equal("Стресът", after[2].Content);
        Assert.Equal("Какво най-много те тревожи?", after[3].Content);
    }

    [Fact]
    public async Task Get_current_turn_reflects_where_the_conversation_left_off_without_persisting_anything()
    {
        var ai = FakeAiService
            .ChattingTurn("Какво те кара да посегнеш към наркотиците?", "reason_check")
            .ThenChattingTurn("Какво те кара да посегнеш към наркотиците?", "reason_check");
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Добре съм", "mood_ok");

        var peek = await connection.InvokeAsync<ChatTurnResponse>("GetCurrentTurn");

        Assert.False(peek.IsError);
        Assert.Equal("Какво те кара да посегнеш към наркотиците?", peek.ReplyText);

        var messages = await MessagesForAsync(userId);

        // The peek used a second /chat call (asserted via ChatCalls below)
        // but must not have written a third row.
        Assert.Equal(2, messages.Count);
        Assert.Equal(2, ai.ChatCalls);
    }

    // ---- Persona (TASK-020) ------------------------------------------------------

    [Fact]
    public async Task A_parent_mode_account_is_sent_to_the_ai_service_as_the_parent_persona()
    {
        var ai = FakeAiService.ChattingTurn("Как мога да помогна днес?", "parent_start");
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);
        await SetModeAsync(factory, token, "parent");

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Синът ми се прибира много късно", optionId: null);

        var sent = JsonSerializer.Deserialize<JsonElement>(ai.ChatRequests[^1]);

        Assert.Equal("parent", sent.GetProperty("persona").GetString());
    }

    [Fact]
    public async Task A_problem_mode_account_is_sent_to_the_ai_service_as_the_psychologist_persona()
    {
        var ai = FakeAiService.ChattingTurn("Какво те кара да посегнеш към наркотиците?", "reason_check");
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);
        await SetModeAsync(factory, token, "problem");

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Добре съм", "mood_ok");

        var sent = JsonSerializer.Deserialize<JsonElement>(ai.ChatRequests[^1]);

        Assert.Equal("psychologist", sent.GetProperty("persona").GetString());
    }

    [Fact]
    public async Task An_account_with_no_mode_set_yet_defaults_to_the_psychologist_persona()
    {
        var ai = FakeAiService.ChattingTurn("Какво те кара да посегнеш към наркотиците?", "reason_check");
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Добре съм", "mood_ok");

        var sent = JsonSerializer.Deserialize<JsonElement>(ai.ChatRequests[^1]);

        Assert.Equal("psychologist", sent.GetProperty("persona").GetString());
    }

    // ---- Privacy ----------------------------------------------------------------

    [Fact]
    public async Task A_strangers_history_never_appears_in_someone_elses()
    {
        var ai = FakeAiService.ChattingTurn("Какво те кара да посегнеш към наркотиците?", "reason_check");
        using var factory = CreateFactory(ai);

        var (strangerToken, _) = await SignedInAsync(factory);
        await using (var strangerConnection = BuildConnection(factory, strangerToken))
        {
            await strangerConnection.StartAsync();
            await SendAsync(strangerConnection, "Нещо лично", optionId: null);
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
        var ai = FakeAiService
            .ChattingTurn("Reply one", "node1")
            .ThenChattingTurn("Reply two", "node2");

        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString,
            aiHandler: ai,
            configurationOverrides: new Dictionary<string, string?>
            {
                ["RateLimiting:ChatPermitLimit"] = "2",
                ["RateLimiting:ChatWindowSeconds"] = "60",
            });
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var first = await SendAsync(connection, "one", optionId: null);
        var second = await SendAsync(connection, "two", optionId: null);

        Assert.False(first.IsError);
        Assert.False(second.IsError);

        // The third call never reaches the AI service at all — only two
        // turns were scripted above, and this would fail with an unscripted
        // call if the throttle did not stop it first.
        var third = await SendAsync(connection, "three", optionId: null);

        Assert.True(third.IsError);
    }

    // ---- Helpers ------------------------------------------------------------------

    private WardlineApiFactory CreateFactory(FakeAiService? ai = null) =>
        new(connectionString: fixture.ConnectionString, aiHandler: ai);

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

    private static Task<ChatTurnResponse> SendAsync(HubConnection connection, string text, string? optionId) =>
        connection.InvokeAsync<ChatTurnResponse>("SendMessage", text, optionId);

    // Sets the signed-in account's mode — the one thing persona is actually
    // resolved from, per TASK-020 (see ChatService.ResolvePersonaAsync).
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
