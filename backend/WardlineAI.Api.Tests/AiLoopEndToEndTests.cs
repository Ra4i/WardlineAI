using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Contracts.Chat;

namespace WardlineAI.Api.Tests;

// TASK-033's second walk: the 24/7 companion chat, against the real AI
// service rather than FakeAiService — see AiServiceFixture for why that is
// the right call here. This is also where TASK-019's crisis test
// (test_a_crisis_phrase_in_free_text_yields_the_crisis_flag_and_an_sos_pointer
// in ai-service/tests/test_chat_endpoint.py) is carried up a level: that
// pytest suite proves the Python service detects a crisis phrase and answers
// with a crisis_flag; what is proved here is that the same phrase, sent
// through the real hub over a real connection, reliably reaches this
// backend, gets persisted, and puts the caller one call away from
// /crisis-resources — the path a person in crisis actually has to walk.
//
// TASK-019's own emotion taxonomy is still a placeholder in chat_flow.py
// today — every turn's emotion_tag is "neutral" (see Message.EmotionTag) —
// so the tone that actually differs by what someone says is not the emotion
// tag but the flow node itself: an ordinary message stays in the guided
// conversation, a crisis phrase always resolves to that persona's crisis
// node with different wording and a pointer to real help. That is the
// behavioural difference this test proves, since it is the one this
// codebase actually implements.
[Collection(nameof(EndToEndCollection))]
public class AiLoopEndToEndTests(PostgresFixture postgres, AiServiceFixture aiService)
{
    [Theory]
    [InlineData("Искам да се самоубия")]
    [InlineData("Порязвам се напоследък")]
    public async Task A_crisis_phrase_reliably_surfaces_crisis_resources(string crisisPhrase)
    {
        using var factory = CreateFactory();
        var (token, userId) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        // An ordinary turn first, so there is a real "before" tone to
        // contrast the crisis turn against, and so the crisis phrase below
        // is not simply the first thing the real flow ever saw.
        var ordinary = await SendAsync(connection, "Добре съм днес", optionId: null);
        Assert.False(ordinary.IsError);
        Assert.False(ordinary.CrisisFlag);

        var crisis = await SendAsync(connection, crisisPhrase, optionId: null);

        Assert.False(crisis.IsError);
        Assert.True(crisis.CrisisFlag);

        // A genuinely different reply — the crisis node's own wording, not
        // the ordinary flow continuing as if nothing was said — and one that
        // still offers a way to keep talking rather than ending the
        // conversation outright (TASK-018's own requirement).
        Assert.NotEqual(ordinary.ReplyText, crisis.ReplyText);
        Assert.NotEmpty(crisis.Options);

        // Persisted on both sides of the exchange, emotion tag included —
        // whatever the AI service returned for it, not invented here.
        await using var context = postgres.CreateContext();
        var messages = await context.Messages
            .Where(message => message.Conversation.UserId == userId)
            .OrderBy(message => message.CreatedAt)
            .ToListAsync();

        Assert.Equal(4, messages.Count);
        var crisisTurnUserMessage = messages[2];
        Assert.Equal(crisisPhrase, crisisTurnUserMessage.Content);
        Assert.False(string.IsNullOrWhiteSpace(crisisTurnUserMessage.EmotionTag));

        // The path a person in crisis actually needs: with crisis_flag back
        // from the chat turn, the same signed-in caller can immediately read
        // real crisis resources — the two features actually connect, not
        // merely each pass their own isolated test.
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var resourcesResponse = await client.GetAsync("/crisis-resources");
        Assert.Equal(HttpStatusCode.OK, resourcesResponse.StatusCode);

        var resources = await resourcesResponse.Content.ReadFromJsonAsync<List<CrisisResourceResponse>>();
        Assert.NotNull(resources);
        Assert.NotEmpty(resources);
    }

    [Fact]
    public async Task Ordinary_conversation_never_raises_the_crisis_flag()
    {
        using var factory = CreateFactory();
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var first = await SendAsync(connection, "Здравей", optionId: null);
        Assert.False(first.IsError);
        Assert.False(first.CrisisFlag);

        var second = await SendAsync(connection, "Имах труден ден, но се справих", optionId: null);
        Assert.False(second.IsError);
        Assert.False(second.CrisisFlag);
    }

    // ---- Helpers ------------------------------------------------------------

    private WardlineApiFactory CreateFactory() => new(
        connectionString: postgres.ConnectionString,
        configurationOverrides: new Dictionary<string, string?>
        {
            ["AiService:BaseUrl"] = aiService.BaseUrl,
        });

    private static HubConnection BuildConnection(WardlineApiFactory factory, string token) =>
        new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/chat", options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();

    private static Task<ChatTurnResponse> SendAsync(HubConnection connection, string text, string? optionId) =>
        connection.InvokeAsync<ChatTurnResponse>("SendMessage", text, optionId);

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
