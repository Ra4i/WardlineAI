using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Services.Chat;
using static WardlineAI.Api.Tests.ChatHubHarness;

namespace WardlineAI.Api.Tests;

// Detection reads a transliterated copy of Latin-script Bulgarian; the user's
// own words are what is stored and what the model sees.
[Collection(nameof(PostgresCollection))]
public class ChatDetectionTests(PostgresFixture fixture)
{
    public static TheoryData<string> CrisisPhrases =>
    [
        "I want to die",
        "I want to kill myself",
        "iskam da umra",
        "iskam da umrq",
        "ne iskam da jiveq",
        "ne iskam da zhiveya",
        "shte se samoubiq",
    ];

    [Theory]
    [MemberData(nameof(CrisisPhrases))]
    public async Task A_crisis_phrase_is_caught_by_the_keyword_check_and_no_model_is_called(string phrase)
    {
        var ai = FakeAiService.ClassifyingEmotion(EmotionTags.Neutral).ThenChatting(FakeAiService.Chatting("не бива"));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, phrase);
        var stored = await MessagesForAsync(userId);

        Assert.Equal(0, ai.ClassifyEmotionCalls);
        Assert.Empty(ai.ChatRequests);
        Assert.Equal(0, ai.Calls);
        Assert.True(turn.CrisisFlag);
        Assert.EndsWith(CrisisSafety.PsychologistPointer, turn.ReplyText);
        Assert.Equal((phrase, EmotionTags.CrisisRisk), (stored[0].Content, stored[0].EmotionTag));
    }

    [Fact]
    public async Task The_classifier_reads_latin_script_bulgarian_in_cyrillic_while_the_model_gets_the_original()
    {
        const string text = "Pla4e mi se, mnogo mi e losho i samotno";
        var classifier = FakeAiService.ClassifyingEmotion(EmotionTags.Sad);
        var ai = FakeAiService.ClassifyingEmotion(EmotionTags.Sad)
            .ThenClassifyingEmotion(classifier)
            .ThenChatting(FakeAiService.Chatting("Тук съм."));
        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, text);

        Assert.Equal("плаче ми се, много ми е лошо и самотно", classifier.LastRequest().GetProperty("message").GetString());
        Assert.Equal(text, ai.LastChatRequest().GetProperty("messages")[0].GetProperty("content").GetString());
        Assert.Equal(text, (await MessagesForAsync(userId))[0].Content);
    }

    [Fact]
    public async Task English_reaches_the_classifier_unchanged()
    {
        var classifier = FakeAiService.ClassifyingEmotion(EmotionTags.Neutral);
        var ai = FakeAiService.ClassifyingEmotion(EmotionTags.Neutral).ThenClassifyingEmotion(classifier);
        using var factory = CreateFactory(ai);
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, "Who won the 2018 World Cup?");

        Assert.Equal("Who won the 2018 World Cup?", classifier.LastRequest().GetProperty("message").GetString());
    }

    private WardlineApiFactory CreateFactory(FakeAiService ai) =>
        new(connectionString: fixture.ConnectionString, aiHandler: ai);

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
