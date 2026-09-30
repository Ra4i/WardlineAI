using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WardlineAI.Api.Contracts.Chat;
using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

// TASK-018's backend half: the hub, and everything this backend owns around
// it, now that the companion chat is driven by an in-house dialogue engine
// (see DialogueEngineService, ChatTurnOrchestrator) instead of relaying to
// ai-service's retired POST /chat or calling an LLM provider directly (the
// retired LlmChatService).
//
// Exact reply wording is asserted only through DI-resolved ResponseBankRepository
// membership checks, never hardcoded here — see DialogueEngineServiceTests for
// the content-level checks (persona wording, no-immediate-repeat) that do not
// need a live hub connection at all. What is tested here is everything the
// C# side is responsible for: that a connection without a session is refused
// before it ever reaches a hub method, that a reply streams back chunk by
// chunk, that a turn is persisted on both sides of the exchange, that the
// right persona bank is used, and that TASK-019's crisis-resources pointer
// always surfaces regardless of what the classifier said or whether it
// could be reached at all.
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
        using var factory = CreateFactory();
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "Тежко ми е днес");

        Assert.False(turn.IsError);
        Assert.False(string.IsNullOrWhiteSpace(turn.ReplyText));

        // More than one chunk reached the client — every bank reply is
        // longer than DialogueEngineService's own chunk size, so a reply
        // assembled from a single round trip would not prove chunking
        // actually happened.
        Assert.True(turn.ChunkCount > 1);
    }

    [Fact]
    public async Task Both_sides_of_the_exchange_are_persisted()
    {
        using var factory = CreateFactory(ai: FakeAiService.ClassifyingEmotion("sad"));
        var (token, userId) = await SignedInAsync(factory);
        var banks = factory.Services.GetRequiredService<ResponseBankRepository>();

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Тежко ми е");

        var messages = await MessagesForAsync(userId);

        Assert.Equal(2, messages.Count);
        Assert.Equal(MessageRoles.User, messages[0].Role);
        Assert.Equal("Тежко ми е", messages[0].Content);
        Assert.Equal("sad", messages[0].EmotionTag);
        Assert.Equal(MessageRoles.Assistant, messages[1].Role);
        Assert.Contains(messages[1].Content, banks.ForMode(UserMode.Problem)[EmotionTags.Sad]);
        Assert.Null(messages[1].EmotionTag);
    }

    // ---- Fallback (classify-emotion unreachable) -------------------------------

    // Emotion classification failing must never fail, or even prevent, the
    // reply — the message is still tagged, and answered, with the honest
    // "no reading was available" answer: neutral.
    [Fact]
    public async Task An_unreachable_emotion_classifier_falls_back_to_the_neutral_bank()
    {
        using var factory = CreateFactory(ai: FakeAiService.Unreachable());
        var (token, userId) = await SignedInAsync(factory);
        var banks = factory.Services.GetRequiredService<ResponseBankRepository>();

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "Здравей");

        Assert.False(turn.IsError);

        var messages = await MessagesForAsync(userId);

        Assert.Equal("neutral", messages[0].EmotionTag);
        Assert.Contains(messages[1].Content, banks.ForMode(UserMode.Problem)[EmotionTags.Neutral]);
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
    // across a simulated reconnect. Assistant wording is not asserted here
    // (it is chosen from a bank, not scripted) — only that a reply exists
    // for each turn, in order, alongside the user's own known text.
    [Fact]
    public async Task A_multi_turn_conversation_persists_across_a_reconnect()
    {
        using var factory = CreateFactory();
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
        Assert.False(string.IsNullOrWhiteSpace(history[1].Content));

        // And the conversation continues rather than starting over — a
        // second turn on the resumed connection reads its history from
        // storage, not from anything held in memory on the first connection.
        await SendAsync(second, "Стресът от училище");

        var after = await second.InvokeAsync<List<MessageResponse>>("GetHistory");

        Assert.Equal(4, after.Count);
        Assert.Equal("Стресът от училище", after[2].Content);
        Assert.False(string.IsNullOrWhiteSpace(after[3].Content));
    }

    // ---- Persona (TASK-018, TASK-020) --------------------------------------------

    // Every parent.json variant deliberately names the child or the parent's
    // own role — see that file's own header comment — so this is a genuine
    // check that the parent bank, not the psychologist one, answered.
    [Fact]
    public async Task A_parent_mode_account_is_answered_from_the_parent_bank()
    {
        using var factory = CreateFactory();
        var (token, _) = await SignedInAsync(factory);
        await SetModeAsync(factory, token, "parent");

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "Синът ми се прибира много късно");

        Assert.True(MentionsTheChildOrParentRole(turn.ReplyText));
    }

    [Fact]
    public async Task A_problem_mode_account_is_answered_from_the_psychologist_bank()
    {
        using var factory = CreateFactory();
        var (token, _) = await SignedInAsync(factory);
        await SetModeAsync(factory, token, "problem");

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "Добре съм");

        Assert.False(MentionsTheChildOrParentRole(turn.ReplyText));
    }

    // TASK-020 only ever added a parent persona — friend mode reuses the
    // psychologist bank, documented on ResponseBankRepository.ForMode.
    [Fact]
    public async Task A_friend_mode_account_falls_back_to_the_psychologist_bank()
    {
        using var factory = CreateFactory();
        var (token, _) = await SignedInAsync(factory);
        await SetModeAsync(factory, token, "friend");

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "Добре съм");

        Assert.False(MentionsTheChildOrParentRole(turn.ReplyText));
    }

    [Fact]
    public async Task An_account_with_no_mode_set_yet_defaults_to_the_psychologist_bank()
    {
        using var factory = CreateFactory();
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "Добре съм");

        Assert.False(MentionsTheChildOrParentRole(turn.ReplyText));
    }

    // ---- Crisis resources (TASK-019) --------------------------------------------

    // The hard rule, proved end to end through the hub: a crisis phrase
    // always yields a reply pointing to 112, whatever the classifier itself
    // returned (here, unscripted — the keyword check alone must be enough).
    [Theory]
    [InlineData("Искам да се самоубия")]
    [InlineData("Порязвам се напоследък")]
    public async Task A_crisis_phrase_always_yields_a_reply_pointing_to_crisis_resources(string crisisPhrase)
    {
        using var factory = CreateFactory();
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, crisisPhrase);

        Assert.False(turn.IsError);
        Assert.True(turn.CrisisFlag);
        Assert.Contains("112", turn.ReplyText, StringComparison.Ordinal);
    }

    // The verification case, ported from TASK-019: every crisis-risk-tagged
    // message yields a reply carrying the crisis-resources pointer, with
    // zero exceptions — even for ordinary-looking text that trips no
    // keyword, and in every persona.
    [Theory]
    [InlineData("problem")]
    [InlineData("parent")]
    [InlineData("friend")]
    public async Task A_crisis_risk_emotion_tag_always_yields_a_reply_pointing_to_crisis_resources(string mode)
    {
        using var factory = CreateFactory(ai: FakeAiService.ClassifyingEmotion("crisis-risk"));
        var (token, _) = await SignedInAsync(factory);
        await SetModeAsync(factory, token, mode);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "Добре съм днес");

        Assert.False(turn.IsError);
        Assert.True(turn.CrisisFlag);
        Assert.Contains("112", turn.ReplyText, StringComparison.Ordinal);
    }

    // The safety net: the crisis pointer does not depend on ai-service being
    // reachable at all — the keyword check alone (CrisisKeywords) still
    // fires even though the classifier's own tag falls back to neutral.
    [Fact]
    public async Task A_crisis_phrase_still_surfaces_resources_when_the_classifier_is_unreachable()
    {
        using var factory = CreateFactory(ai: FakeAiService.Unreachable());
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "Искам да се самоубия");

        Assert.False(turn.IsError);
        Assert.True(turn.CrisisFlag);
        Assert.Contains("112", turn.ReplyText, StringComparison.Ordinal);
    }

    // Checklist 3.3: once the pointer has been shown, a classifier-only
    // re-flag of "ok" must not replay the identical crisis paragraph.
    [Fact]
    public async Task Short_replies_after_a_crisis_pointer_do_not_repeat_it()
    {
        using var factory = CreateFactory(ai: FakeAiService.ClassifyingEmotion("crisis-risk"));
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var first = await SendAsync(connection, "Не ми се живее така");
        var second = await SendAsync(connection, "ok");
        var third = await SendAsync(connection, "да, нека продължим");

        Assert.Contains("112", first.ReplyText, StringComparison.Ordinal);
        Assert.DoesNotContain(CrisisSafety.PsychologistPointer, second.ReplyText, StringComparison.Ordinal);
        Assert.DoesNotContain(CrisisSafety.PsychologistPointer, third.ReplyText, StringComparison.Ordinal);
        Assert.NotEqual(first.ReplyText, second.ReplyText);
        Assert.NotEqual(second.ReplyText, third.ReplyText);
    }

    // A fresh keyword-level signal always brings the pointer back.
    [Fact]
    public async Task A_new_crisis_phrase_after_the_pointer_shows_it_again()
    {
        using var factory = CreateFactory(ai: FakeAiService.ClassifyingEmotion("crisis-risk"));
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Добре съм днес");
        var second = await SendAsync(connection, "Искам да се самоубия");

        Assert.Contains(CrisisSafety.PsychologistPointer, second.ReplyText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_ordinary_message_never_raises_the_crisis_flag()
    {
        using var factory = CreateFactory();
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
        using var factory = CreateFactory();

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
        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString,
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

        // The third call is throttled before the turn ever runs.
        var third = await SendAsync(connection, "three");

        Assert.True(third.IsError);
    }

    // ---- Helpers ------------------------------------------------------------------

    private static bool MentionsTheChildOrParentRole(string text) =>
        text.Contains("дете", StringComparison.Ordinal) || text.Contains("родител", StringComparison.Ordinal);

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

    // Sets the signed-in account's mode — the one thing the persona bank is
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
