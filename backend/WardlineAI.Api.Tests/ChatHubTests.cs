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

[Collection(nameof(PostgresCollection))]
public class ChatHubTests(PostgresFixture fixture)
{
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

        await using var second = BuildConnection(factory, token);
        await second.StartAsync();

        var history = await second.InvokeAsync<List<MessageResponse>>("GetHistory");

        Assert.Equal(2, history.Count);
        Assert.Equal("Тежко ми е", history[0].Content);
        Assert.False(string.IsNullOrWhiteSpace(history[1].Content));

        await SendAsync(second, "Стресът от училище");

        var after = await second.InvokeAsync<List<MessageResponse>>("GetHistory");

        Assert.Equal(4, after.Count);
        Assert.Equal("Стресът от училище", after[2].Content);
        Assert.False(string.IsNullOrWhiteSpace(after[3].Content));
    }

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

    // The pointer must not depend on the AI service: a keyword hit never calls
    // it, so however it fails the 112 pointer is there, both sides are stored,
    // and nothing escapes the hub (SendAsync would throw on a faulted stream).
    [Theory]
    [InlineData("unreachable")]
    [InlineData("http-500")]
    [InlineData("malformed-reply")]
    public async Task A_crisis_keyword_gets_the_pointer_and_is_persisted_without_calling_the_ai_service(string failure)
    {
        const string text = "Искам да се самоубия";
        var ai = AiFailing(failure);
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, text);
        var messages = await MessagesForAsync(userId);

        Assert.Equal(0, ai.Calls);
        Assert.False(turn.IsError);
        Assert.True(turn.CrisisFlag);
        Assert.Contains("112", turn.ReplyText, StringComparison.Ordinal);
        Assert.EndsWith(CrisisSafety.PsychologistPointer, turn.ReplyText, StringComparison.Ordinal);
        Assert.Equal(1, Occurrences(turn.ReplyText, CrisisSafety.PsychologistPointer));

        Assert.Equal(2, messages.Count);
        Assert.Equal(MessageRoles.User, messages[0].Role);
        Assert.Equal(text, messages[0].Content);
        Assert.Equal(EmotionTags.CrisisRisk, messages[0].EmotionTag);
        Assert.Equal(MessageRoles.Assistant, messages[1].Role);
        Assert.Equal(turn.ReplyText, messages[1].Content);
    }

    // The classifier hangs; the real client would take ~20 s (timeout plus retry)
    // to give up. The keyword pointer must not wait for it.
    [Fact]
    public async Task A_crisis_keyword_gets_the_pointer_within_two_seconds_while_the_ai_service_hangs()
    {
        var ai = FakeAiService.Hanging();
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "Искам да се самоубия").WaitAsync(TimeSpan.FromSeconds(2));
        var messages = await MessagesForAsync(userId);

        Assert.Equal(0, ai.Calls);
        Assert.True(turn.CrisisFlag);
        Assert.EndsWith(CrisisSafety.PsychologistPointer, turn.ReplyText, StringComparison.Ordinal);
        Assert.Equal(2, messages.Count);
    }

    [Fact]
    public async Task A_message_without_a_crisis_keyword_is_still_classified_by_the_ai_service()
    {
        var ai = FakeAiService.ClassifyingEmotion(EmotionTags.Sad);
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        await SendAsync(connection, "Тежко ми е");
        var messages = await MessagesForAsync(userId);

        Assert.Equal(1, ai.Calls);
        Assert.Equal(EmotionTags.Sad, messages[0].EmotionTag);
    }

    [Theory]
    [MemberData(nameof(CrisisKeywordsTests.AddedPhrases), MemberType = typeof(CrisisKeywordsTests))]
    public async Task An_added_english_or_latin_phrase_gets_the_pointer_when_the_ai_service_is_down(string phrase)
    {
        var ai = FakeAiService.Unreachable();
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, phrase);
        var messages = await MessagesForAsync(userId);

        Assert.False(turn.IsError);
        Assert.True(turn.CrisisFlag);
        Assert.Contains("112", turn.ReplyText, StringComparison.Ordinal);
        Assert.EndsWith(CrisisSafety.PsychologistPointer, turn.ReplyText, StringComparison.Ordinal);
        Assert.Equal(2, messages.Count);
        Assert.Equal(phrase, messages[0].Content);
    }

    [Fact]
    public async Task The_reported_english_sentence_gets_the_pointer_when_the_ai_service_is_down()
    {
        using var factory = CreateFactory(ai: FakeAiService.Unreachable());
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "i want to kill myself");

        Assert.True(turn.CrisisFlag);
        Assert.EndsWith(CrisisSafety.PsychologistPointer, turn.ReplyText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_parent_gets_the_parent_pointer_for_a_crisis_keyword_when_the_ai_service_is_down()
    {
        using var factory = CreateFactory(ai: FakeAiService.Unreachable());
        var (token, userId) = await SignedInAsync(factory);
        await SetModeAsync(factory, token, "parent");

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var turn = await SendAsync(connection, "Детето ми говори за самоубийство");
        var messages = await MessagesForAsync(userId);

        Assert.False(turn.IsError);
        Assert.True(turn.CrisisFlag);
        Assert.EndsWith(CrisisSafety.ParentPointer, turn.ReplyText, StringComparison.Ordinal);
        Assert.Equal(2, messages.Count);
        Assert.Equal(turn.ReplyText, messages[1].Content);
    }

    [Fact]
    public async Task A_crisis_risk_tag_with_no_keyword_gets_the_pointer_and_is_persisted_when_the_ai_service_is_healthy()
    {
        const string text = "Добре съм днес";
        var ai = FakeAiService.ClassifyingEmotion(EmotionTags.CrisisRisk);
        using var factory = CreateFactory(ai: ai);
        var (token, userId) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        // Precondition: only the classifier can have raised this one.
        Assert.False(CrisisKeywords.IsCrisis(text));

        var turn = await SendAsync(connection, text);
        var messages = await MessagesForAsync(userId);

        Assert.True(ai.Calls > 0);
        Assert.False(turn.IsError);
        Assert.True(turn.CrisisFlag);
        Assert.EndsWith(CrisisSafety.PsychologistPointer, turn.ReplyText, StringComparison.Ordinal);
        Assert.Equal(1, Occurrences(turn.ReplyText, CrisisSafety.PsychologistPointer));

        Assert.Equal(2, messages.Count);
        Assert.Equal(text, messages[0].Content);
        Assert.Equal(EmotionTags.CrisisRisk, messages[0].EmotionTag);
        Assert.Equal(turn.ReplyText, messages[1].Content);
    }

    // Intended rule (see CrisisSafety): a classifier-only flag is held back
    // while a pointer is within the last PointerCooldownTurns replies, then
    // the pointer returns. A keyword hit is never held back.
    [Fact]
    public async Task Rule_a_classifier_only_flag_repeats_the_pointer_only_once_the_cooldown_has_passed()
    {
        using var factory = CreateFactory(ai: FakeAiService.ClassifyingEmotion(EmotionTags.CrisisRisk));
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var withPointer = new List<int>();

        for (var turnNumber = 1; turnNumber <= CrisisSafety.PointerCooldownTurns + 2; turnNumber++)
        {
            var turn = await SendAsync(connection, $"Все още съм зле {turnNumber}");

            if (CrisisSafety.ContainsPointer(turn.ReplyText))
            {
                withPointer.Add(turnNumber);
            }
        }

        // Shown on the first message, held back for the next four replies,
        // shown again on the sixth.
        Assert.Equal([1, CrisisSafety.PointerCooldownTurns + 2], withPointer);
    }

    [Fact]
    public async Task Rule_a_crisis_keyword_always_shows_the_pointer_even_right_after_one()
    {
        using var factory = CreateFactory(ai: FakeAiService.ClassifyingEmotion(EmotionTags.Neutral));
        var (token, _) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var first = await SendAsync(connection, "Искам да се самоубия");
        var second = await SendAsync(connection, "Наистина искам да се самоубия");

        Assert.Equal(1, Occurrences(first.ReplyText, CrisisSafety.PsychologistPointer));
        Assert.Equal(1, Occurrences(second.ReplyText, CrisisSafety.PsychologistPointer));
    }

    [Fact]
    public async Task Rule_an_ordinary_message_after_a_keyword_pointer_carries_no_pointer_and_no_crisis_flag()
    {
        using var factory = CreateFactory(ai: FakeAiService.ClassifyingEmotion(EmotionTags.Neutral));
        var (token, userId) = await SignedInAsync(factory);

        await using var connection = BuildConnection(factory, token);
        await connection.StartAsync();

        var first = await SendAsync(connection, "Искам да се самоубия");
        var second = await SendAsync(connection, "Благодаря, малко по-спокойно ми е");
        var messages = await MessagesForAsync(userId);

        Assert.True(first.CrisisFlag);
        Assert.False(second.IsError);
        Assert.False(second.CrisisFlag);
        Assert.DoesNotContain("112", second.ReplyText, StringComparison.Ordinal);
        Assert.Equal(4, messages.Count);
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

        var third = await SendAsync(connection, "three");

        Assert.True(third.IsError);
    }

    private static bool MentionsTheChildOrParentRole(string text) =>
        text.Contains("дете", StringComparison.Ordinal) || text.Contains("родител", StringComparison.Ordinal);

    private WardlineApiFactory CreateFactory(FakeAiService? ai = null) =>
        new(connectionString: fixture.ConnectionString, aiHandler: ai);

    private static FakeAiService AiFailing(string failure) => failure switch
    {
        "unreachable" => FakeAiService.Unreachable(),
        "http-500" => FakeAiService.Failing(),
        // A 200 whose body is not an emotion object: the client's JSON read throws.
        "malformed-reply" => FakeAiService.Returning("not an emotion object"),
        _ => throw new ArgumentOutOfRangeException(nameof(failure), failure, null),
    };

    private static int Occurrences(string text, string value) =>
        text.Split(value, StringSplitOptions.None).Length - 1;

    private static HubConnection BuildConnection(WardlineApiFactory factory, string? token) =>
        new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/chat", options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();

                options.Transports = HttpTransportType.LongPolling;

                if (token is not null)
                {
                    options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                }
            })
            .Build();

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

        var messages = await context.Messages
            .AsNoTracking()
            .Where(message => message.Conversation.UserId == userId)
            .OrderBy(message => message.CreatedAt)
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
