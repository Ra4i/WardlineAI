using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Services.Chat;
using static WardlineAI.Api.Tests.ChatHubHarness;

namespace WardlineAI.Api.Tests;

// The stored emotion tag, end to end through the real AI service and its
// trained classifier: Latin-script Bulgarian is transliterated before it is
// classified, and a message the classifier has no word for is neutral.
[Collection(nameof(EndToEndCollection))]
public class ChatEmotionEndToEndTests(PostgresFixture postgres, AiServiceFixture aiService)
{
    [Theory]
    [InlineData("ok", EmotionTags.Neutral)]
    [InlineData("I had pizza for lunch today.", EmotionTags.Neutral)]
    [InlineData("Pla4e mi se, mnogo mi e losho i samotno", EmotionTags.Sad)]
    [InlineData("Плаче ми се, много ми е лошо и самотно", EmotionTags.Sad)]
    public async Task A_message_is_stored_with_the_tag_the_real_classifier_gives_it(string text, string expected)
    {
        using var factory = CreateFactory();
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var turn = await SendAsync(connection, text);

        await using var context = postgres.CreateContext();
        var stored = await context.Messages
            .Where(message => message.Conversation.UserId == userId && message.Role == MessageRoles.User)
            .SingleAsync();

        Assert.False(turn.CrisisFlag);
        Assert.Equal(text, TestEncryption.ContentOf(stored));
        Assert.Equal(expected, stored.EmotionTag);
    }

    private WardlineApiFactory CreateFactory() => new(
        connectionString: postgres.ConnectionString,
        configurationOverrides: new Dictionary<string, string?>
        {
            ["AiService:BaseUrl"] = aiService.BaseUrl,
            ["AiService:ApiKey"] = AiServiceFixture.ApiKey,
        });
}
