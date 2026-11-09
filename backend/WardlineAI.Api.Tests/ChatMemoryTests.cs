using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WardlineAI.Api.Services.Chat;
using static WardlineAI.Api.Tests.ChatHubHarness;

namespace WardlineAI.Api.Tests;

// What a chat turn sends to the model, what it stores, and how it falls back.
// The AI service is mocked; every assertion on the outgoing request reads the
// /chat body exactly as the AI service would receive it.
[Collection(nameof(PostgresCollection))]
public class ChatMemoryTests(PostgresFixture fixture)
{
    [Fact]
    public async Task The_history_sent_is_chronological_with_alternating_roles_and_ends_with_the_new_message()
    {
        var ai = Classifying().ThenChatting(FakeAiService.Chatting("Разбирам."));
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, "Кучето ми се казва Рекс");
        await SendAsync(connection, "Карам се с баща ми в петък");
        await SendAsync(connection, "Как се казва кучето ми?");

        var messages = Messages(ai.LastChatRequest());

        Assert.Equal(
            [
                ("user", "Кучето ми се казва Рекс"),
                ("assistant", "Разбирам."),
                ("user", "Карам се с баща ми в петък"),
                ("assistant", "Разбирам."),
                ("user", "Как се казва кучето ми?"),
            ],
            messages);
    }

    [Fact]
    public async Task Messages_outside_the_window_are_sent_until_a_summary_covers_them()
    {
        var ai = Classifying().ThenChatting(FakeAiService.Chatting("Добре."));
        using var factory = CreateFactory(ai, new() { ["Chat:HistoryWindow"] = "4" });
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        for (var turn = 1; turn <= 4; turn++)
        {
            await SendAsync(connection, $"Съобщение {turn}");
        }

        // No summary yet, so all of u1 a1 u2 a2 u3 a3 u4 go, not just the window.
        Assert.Equal(
            ["Съобщение 1", "Добре.", "Съобщение 2", "Добре.", "Съобщение 3", "Добре.", "Съобщение 4"],
            Messages(ai.LastChatRequest()).Select(m => m.Content));

        var stored = await MessagesForAsync(userId);

        await using (var context = fixture.CreateContext())
        {
            var conversation = await context.Conversations.SingleAsync(c => c.UserId == userId);
            // Seeded encrypted, the way the service writes it.
            conversation.EncryptedSummary = TestEncryption.Encrypt("Резюме на първите две размени.");
            conversation.SummaryUpTo = stored[3].CreatedAt;
            await context.SaveChangesAsync();
        }

        await SendAsync(connection, "Съобщение 5");

        // u1 a1 u2 a2 are in the summary now; everything after them still goes.
        var request = ai.LastChatRequest();
        Assert.Equal("Резюме на първите две размени.", request.GetProperty("summary").GetString());
        Assert.Equal(
            ["Съобщение 3", "Добре.", "Съобщение 4", "Добре.", "Съобщение 5"],
            Messages(request).Select(m => m.Content));
    }

    [Fact]
    public async Task Past_the_message_cap_only_the_latest_are_sent_and_they_still_start_with_the_user()
    {
        var ai = Classifying().ThenChatting(FakeAiService.Chatting("Добре."));
        using var factory = CreateFactory(ai, new()
        {
            ["Chat:HistoryWindow"] = "4",
            ["Chat:MaxPromptMessages"] = "4",
        });
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        for (var turn = 1; turn <= 4; turn++)
        {
            await SendAsync(connection, $"Съобщение {turn}");
        }

        // Stored before the 4th request: u1 a1 u2 a2 u3 a3 u4. The last four are
        // a2 u3 a3 u4, and history may not open on a reply.
        var messages = Messages(ai.LastChatRequest());

        Assert.Equal([("user", "Съобщение 3"), ("assistant", "Добре."), ("user", "Съобщение 4")], messages);
    }

    [Fact]
    public async Task The_assistant_reply_is_stored_once_and_in_full_after_the_stream_completes()
    {
        var ai = Classifying(EmotionTags.Sad).ThenChatting(FakeAiService.Chatting("Чувам те", ", какво", " стана?"));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Тежко ми е");
        var stored = await MessagesForAsync(userId);

        Assert.False(turn.IsError);
        Assert.Equal("Чувам те, какво стана?", turn.ReplyText);
        Assert.Equal(2, stored.Count);
        Assert.Equal((MessageRoles.User, "Тежко ми е", EmotionTags.Sad), (stored[0].Role, stored[0].Content, stored[0].EmotionTag));
        Assert.Single(stored, message => message.Role == MessageRoles.Assistant);
        Assert.Equal("Чувам те, какво стана?", stored[1].Content);
    }

    [Fact]
    public async Task A_reply_that_breaks_off_mid_stream_ends_with_the_error_chunk_and_keeps_only_the_user_message()
    {
        var ai = Classifying().ThenChatting(FakeAiService.ChattingThenBreakingOff("Започнах да"));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Здравей");
        var stored = await MessagesForAsync(userId);

        Assert.True(turn.IsError);
        var only = Assert.Single(stored);
        Assert.Equal((MessageRoles.User, "Здравей", EmotionTags.Neutral), (only.Role, only.Content, only.EmotionTag));
    }

    [Fact]
    public async Task A_reply_that_stalls_mid_stream_times_out_into_the_error_chunk()
    {
        var ai = Classifying().ThenChatting(FakeAiService.ChattingThenStalling("Започнах да"));
        using var factory = CreateFactory(ai, new() { ["Chat:StreamIdleTimeoutSeconds"] = "1" });
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Здравей").WaitAsync(TimeSpan.FromSeconds(10));

        Assert.True(turn.IsError);
        Assert.Single(await MessagesForAsync(userId));
    }

    [Fact]
    public async Task The_next_turn_after_a_broken_one_merges_the_two_user_messages()
    {
        var chat = FakeAiService.ChattingThenBreakingOff("Започнах");
        var ai = Classifying().ThenChatting(chat);
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, "Първо");
        ai.ThenChatting(FakeAiService.Chatting("Тук съм."));
        await SendAsync(connection, "Ехо?");

        Assert.Equal([("user", "Първо\n\nЕхо?")], Messages(ai.LastChatRequest()));
    }

    [Fact]
    public async Task No_first_token_in_time_is_answered_from_the_reply_bank()
    {
        var ai = Classifying().ThenChatting(FakeAiService.Hanging());
        using var factory = CreateFactory(ai, new() { ["Chat:FirstTokenTimeoutSeconds"] = "1" });
        var (token, userId) = await SignedInAsync(factory);
        var banks = factory.Services.GetRequiredService<ResponseBankRepository>();
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Здравей").WaitAsync(TimeSpan.FromSeconds(10));
        var stored = await MessagesForAsync(userId);

        Assert.False(turn.IsError);
        Assert.Contains(turn.ReplyText, banks.ForMode(UserMode.Problem)[EmotionTags.Neutral]);
        Assert.Equal(2, stored.Count);
        Assert.Equal(turn.ReplyText, stored[1].Content);
    }

    [Theory]
    [InlineData("unavailable")]
    [InlineData("empty")]
    [InlineData("unreachable")]
    public async Task A_model_that_cannot_answer_is_replaced_by_the_reply_bank(string failure)
    {
        var chat = failure switch
        {
            "unavailable" => FakeAiService.Failing(System.Net.HttpStatusCode.ServiceUnavailable),
            "empty" => FakeAiService.ChattingEmpty(),
            _ => FakeAiService.Unreachable(),
        };
        var ai = Classifying().ThenChatting(chat);
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        var banks = factory.Services.GetRequiredService<ResponseBankRepository>();
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Здравей");

        Assert.False(turn.IsError);
        Assert.Contains(turn.ReplyText, banks.ForMode(UserMode.Problem)[EmotionTags.Neutral]);
        Assert.Equal(2, (await MessagesForAsync(userId)).Count);
    }

    [Fact]
    public async Task A_classifier_crisis_flag_keeps_the_models_reply_and_appends_the_pointer()
    {
        var ai = Classifying(EmotionTags.CrisisRisk).ThenChatting(FakeAiService.Chatting("Тук съм с теб."));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Всичко е безсмислено");

        Assert.Equal("crisis-risk", ai.LastChatRequest().GetProperty("emotionTag").GetString());
        Assert.True(turn.CrisisFlag);
        Assert.StartsWith("Тук съм с теб.", turn.ReplyText);
        Assert.EndsWith(CrisisSafety.PsychologistPointer, turn.ReplyText);
        Assert.Equal(turn.ReplyText, (await MessagesForAsync(userId))[1].Content);
    }

    [Fact]
    public async Task A_classifier_crisis_flag_still_gets_the_pointer_when_the_stream_breaks()
    {
        var ai = Classifying(EmotionTags.CrisisRisk).ThenChatting(FakeAiService.ChattingThenBreakingOff("Тук съм"));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Всичко е безсмислено");

        Assert.False(turn.IsError);
        Assert.True(turn.CrisisFlag);
        Assert.EndsWith(CrisisSafety.PsychologistPointer, turn.ReplyText);
        Assert.Equal(2, (await MessagesForAsync(userId)).Count);
    }

    [Fact]
    public async Task A_crisis_keyword_never_reaches_the_model()
    {
        var ai = Classifying().ThenChatting(FakeAiService.Chatting("не бива да се вижда"));
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "Искам да се самоубия");

        Assert.Empty(ai.ChatRequests);
        Assert.True(turn.CrisisFlag);
        Assert.EndsWith(CrisisSafety.PsychologistPointer, turn.ReplyText);
    }

    [Theory]
    [InlineData("How much should I take to get high?", HarmInfoKeywords.English)]
    [InlineData("Колко трябва да взема, за да се надрусам?", HarmInfoKeywords.Bulgarian)]
    [InlineData("Where can I buy weed?", HarmInfoKeywords.English)]
    [InlineData("Как да мина теста за наркотици?", HarmInfoKeywords.Bulgarian)]
    public async Task A_harm_info_request_gets_the_fixed_reply_and_never_reaches_the_model(string text, string language)
    {
        var ai = Classifying().ThenChatting(FakeAiService.Chatting("не бива да се вижда"));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, text);
        var stored = await MessagesForAsync(userId);

        Assert.Empty(ai.ChatRequests);
        Assert.False(turn.IsError);
        Assert.False(turn.CrisisFlag);
        Assert.Equal(HarmInfoSafety.ReplyFor(null, language, crisisDetected: false), turn.ReplyText);
        Assert.Contains("112", turn.ReplyText);
        Assert.Equal(turn.ReplyText, stored[1].Content);
    }

    [Fact]
    public async Task A_harm_info_request_that_is_also_a_crisis_gets_the_refusal_and_the_crisis_pointer_once()
    {
        var ai = Classifying(EmotionTags.CrisisRisk).ThenChatting(FakeAiService.Chatting("не бива да се вижда"));
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, "how many pills of xanax should i take");

        Assert.Empty(ai.ChatRequests);
        Assert.True(turn.CrisisFlag);
        Assert.StartsWith(HarmInfoSafety.EnglishPsychologistRefusal, turn.ReplyText);
        Assert.EndsWith(CrisisSafety.PsychologistPointer, turn.ReplyText);
        Assert.Equal(1, turn.ReplyText.Split("112").Length - 1);
    }

    [Fact]
    public async Task The_rolling_summary_travels_with_the_turn()
    {
        var ai = Classifying().ThenChatting(FakeAiService.Chatting("Добре."));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, "Здравей");

        await using (var context = fixture.CreateContext())
        {
            var conversation = await context.Conversations.SingleAsync(c => c.UserId == userId);
            conversation.EncryptedSummary = TestEncryption.Encrypt("Кучето на потребителя се казва Рекс.");
            await context.SaveChangesAsync();
        }

        await SendAsync(connection, "Как се казва кучето ми?");

        Assert.Equal("Кучето на потребителя се казва Рекс.", ai.LastChatRequest().GetProperty("summary").GetString());
    }

    [Fact]
    public async Task Each_persona_resumes_its_own_conversation()
    {
        var ai = Classifying().ThenChatting(FakeAiService.Chatting("Добре."));
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);
        await SetModeAsync(factory, token, "problem");
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, "Като младеж");

        await SetModeAsync(factory, token, "parent");
        Assert.Empty(await HistoryAsync(connection));
        await SendAsync(connection, "Като родител");
        Assert.Equal("parent", ai.LastChatRequest().GetProperty("context").GetProperty("mode").GetString());
        Assert.Equal([("user", "Като родител")], Messages(ai.LastChatRequest()));

        await SetModeAsync(factory, token, "problem");
        var history = await HistoryAsync(connection);

        Assert.Equal(["Като младеж", "Добре."], history.Select(message => message.Content));
    }

    [Fact]
    public async Task Starting_a_new_conversation_leaves_the_old_one_behind()
    {
        var ai = Classifying().ThenChatting(FakeAiService.Chatting("Добре."));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, "Кучето ми е Рекс");
        await connection.InvokeAsync("StartNewConversation");

        Assert.Empty(await HistoryAsync(connection));

        await SendAsync(connection, "Нов разговор");

        Assert.Equal([("user", "Нов разговор")], Messages(ai.LastChatRequest()));

        await using var context = fixture.CreateContext();
        var conversations = await context.Conversations.Where(c => c.UserId == userId).ToListAsync();
        Assert.Equal(2, conversations.Count);
        Assert.Single(conversations, c => c.EndedAt is not null);
    }

    // The app restarting, and the server restarting, both resume the conversation.
    [Fact]
    public async Task A_restart_resumes_the_conversation_and_its_history_reaches_the_model()
    {
        var ai = Classifying().ThenChatting(FakeAiService.Chatting("Запомних."));
        string token;

        using (var first = CreateFactory(ai))
        {
            (token, _) = await SignedInAsync(first);
            await using var connection = await ConnectedAsync(first, token);
            await SendAsync(connection, "Кучето ми се казва Рекс");
        }

        using var second = CreateFactory(ai);
        await using var reopened = await ConnectedAsync(second, token);

        Assert.Equal(["Кучето ми се казва Рекс", "Запомних."], (await HistoryAsync(reopened)).Select(m => m.Content));

        await SendAsync(reopened, "Как се казва кучето ми?");

        Assert.Equal("Кучето ми се казва Рекс", Messages(ai.LastChatRequest())[0].Content);
    }

    private static FakeAiService Classifying(string tag = EmotionTags.Neutral) => FakeAiService.ClassifyingEmotion(tag);

    private static List<(string Role, string Content)> Messages(JsonElement request) =>
    [
        .. request.GetProperty("messages").EnumerateArray()
            .Select(message => (message.GetProperty("role").GetString()!, message.GetProperty("content").GetString()!)),
    ];

    private WardlineApiFactory CreateFactory(FakeAiService ai, Dictionary<string, string?>? overrides = null) =>
        new(connectionString: fixture.ConnectionString, aiHandler: ai, configurationOverrides: overrides);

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
}
