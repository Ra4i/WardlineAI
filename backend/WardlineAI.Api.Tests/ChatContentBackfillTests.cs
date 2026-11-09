using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WardlineAI.Api.Services.Chat;
using static WardlineAI.Api.Tests.ChatHubHarness;

namespace WardlineAI.Api.Tests;

// The one-time upgrade step: conversations written before chat content was
// encrypted are moved into the encrypted columns at startup. Rows are seeded
// with raw SQL, which is the only way to write the plaintext columns now.
[Collection(nameof(PostgresCollection))]
public class ChatContentBackfillTests(PostgresFixture fixture)
{
    private const string Question = "Как да се справя с кризата?";

    private const string Plain = "Ето какво можеш да опиташ.";

    private const string WithPointer = "Обади се на 112 веднага. " + CrisisSafety.PsychologistPointer;

    private const string OldSummary = "Потребителят говори за кризата си.";

    [Fact]
    public async Task Plaintext_messages_and_summaries_are_encrypted_and_the_plaintext_is_cleared()
    {
        using var factory = CreateFactory();
        var (_, userId) = await SignedInAsync(factory);
        var conversationId = await SeedPlaintextAsync(userId);

        var result = await RunAsync(factory);

        Assert.Equal(3, result.Messages);
        Assert.Equal(1, result.Summaries);

        await using var context = fixture.CreateContext();

        var messages = await context.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync();

        Assert.Equal(
            [Question, Plain, WithPointer],
            messages.Select(TestEncryption.ContentOf).ToList());

        Assert.All(messages, message => Assert.Null(message.Content));
        Assert.All(messages, message => Assert.NotNull(message.EncryptedContent));

        var conversation = await context.Conversations.AsNoTracking().SingleAsync(c => c.Id == conversationId);

        Assert.Null(conversation.Summary);
        Assert.Equal(OldSummary, TestEncryption.SummaryOf(conversation));
    }

    // The flag the crisis-pointer cooldown now reads did not exist before this
    // change, so the backfill has to derive it while the text is readable.
    [Fact]
    public async Task The_crisis_pointer_flag_is_derived_from_the_old_replies()
    {
        using var factory = CreateFactory();
        var (_, userId) = await SignedInAsync(factory);
        var conversationId = await SeedPlaintextAsync(userId);

        await RunAsync(factory);

        await using var context = fixture.CreateContext();

        var replies = await context.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId && m.Role == MessageRoles.Assistant)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync();

        Assert.Equal([false, true], replies.Select(reply => reply.ContainsCrisisPointer).ToList());
    }

    [Fact]
    public async Task A_second_run_reports_nothing_and_changes_nothing()
    {
        using var factory = CreateFactory();
        var (_, userId) = await SignedInAsync(factory);
        var conversationId = await SeedPlaintextAsync(userId);

        await RunAsync(factory);

        var afterFirst = await FingerprintAsync(conversationId);

        var second = await RunAsync(factory);

        Assert.Equal(0, second.Messages);
        Assert.Equal(0, second.Summaries);
        Assert.Equal(afterFirst, await FingerprintAsync(conversationId));

        // And a third, to be sure a repeat is not re-encrypting with a fresh
        // nonce each time, which would change the bytes without any error.
        var third = await RunAsync(factory);

        Assert.Equal(0, third.Messages);
        Assert.Equal(afterFirst, await FingerprintAsync(conversationId));
    }

    [Fact]
    public async Task A_database_with_nothing_to_move_reports_zero()
    {
        using var factory = CreateFactory();
        await SignedInAsync(factory);

        var result = await RunAsync(factory);

        Assert.Equal(0, result.Messages);
        Assert.Equal(0, result.Summaries);
    }

    // A conversation half way through an interrupted backfill: the already
    // encrypted rows must be left exactly as they are.
    [Fact]
    public async Task Rows_that_are_already_encrypted_are_untouched()
    {
        using var factory = CreateFactory();
        var (_, userId) = await SignedInAsync(factory);
        var conversationId = await SeedPlaintextAsync(userId);

        var encryptedFirst = TestEncryption.Encrypt(Question);

        await using (var context = fixture.CreateContext())
        {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE messages SET encrypted_content = {encryptedFirst}, content = NULL
                WHERE conversation_id = {conversationId} AND role = 'user'
                """);
        }

        var result = await RunAsync(factory);

        Assert.Equal(2, result.Messages);

        await using var reread = fixture.CreateContext();

        var user = await reread.Messages
            .AsNoTracking()
            .SingleAsync(m => m.ConversationId == conversationId && m.Role == MessageRoles.User);

        Assert.Equal(Convert.ToHexString(encryptedFirst), Convert.ToHexString(user.EncryptedContent!));
    }

    // What the upgrade is for: a conversation written before this change reads
    // back through the hub, in order, with its text intact.
    [Fact]
    public async Task A_backfilled_conversation_reads_back_through_the_hub_in_order()
    {
        using var factory = CreateFactory();
        var (token, userId) = await SignedInAsync(factory);
        await SeedPlaintextAsync(userId);

        await RunAsync(factory);

        await using var connection = await ConnectedAsync(factory, token);
        var history = await HistoryAsync(connection);

        Assert.Equal(
            [
                (MessageRoles.User, Question),
                (MessageRoles.Assistant, Plain),
                (MessageRoles.Assistant, WithPointer),
            ],
            history.Select(message => (message.Role, message.Content)).ToList());
    }

    // The summary the backfill moved is the one the next turn sends, so a
    // conversation does not lose its memory in the upgrade.
    [Fact]
    public async Task The_backfilled_summary_is_the_one_the_next_turn_sends()
    {
        var ai = FakeAiService.ClassifyingEmotion(EmotionTags.Neutral)
            .ThenChatting(FakeAiService.Chatting("Разбирам."));

        using var factory = CreateFactory(ai);
        var (token, userId) = await SignedInAsync(factory);
        await SeedPlaintextAsync(userId);

        await RunAsync(factory);

        await using var connection = await ConnectedAsync(factory, token);
        await SendAsync(connection, "И сега?");

        Assert.Equal(OldSummary, ai.LastChatRequest().GetProperty("summary").GetString());
    }

    // --- helpers ----------------------------------------------------------------------

    private WardlineApiFactory CreateFactory(FakeAiService? ai = null) =>
        new(connectionString: fixture.ConnectionString,
            aiHandler: ai ?? FakeAiService.ClassifyingEmotion(EmotionTags.Neutral)
                .ThenChatting(FakeAiService.Chatting("Разбирам.")));

    private static async Task<BackfillResult> RunAsync(WardlineApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();

        return await scope.ServiceProvider
            .GetRequiredService<ChatContentBackfill>()
            .RunAsync(CancellationToken.None);
    }

    // Writes a conversation the way the app did before encryption: plaintext
    // columns filled, encrypted columns null, contains_crisis_pointer default.
    private async Task<Guid> SeedPlaintextAsync(Guid userId)
    {
        await using var context = fixture.CreateContext();

        var conversationId = Guid.NewGuid();
        var started = DateTimeOffset.UtcNow.AddHours(-2);

        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO conversations (id, user_id, title, mode, summary, started_at, created_at, updated_at)
            VALUES ({conversationId}, {userId}, 'Стар разговор', NULL, {OldSummary}, {started}, {started}, {started})
            """);

        var rows = new (string Role, string Content, int Minute)[]
        {
            (MessageRoles.User, Question, 0),
            (MessageRoles.Assistant, Plain, 1),
            (MessageRoles.Assistant, WithPointer, 2),
        };

        foreach (var (role, content, minute) in rows)
        {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO messages (id, conversation_id, role, content, created_at)
                VALUES ({Guid.NewGuid()}, {conversationId}, {role}, {content}, {started.AddMinutes(minute)})
                """);
        }

        return conversationId;
    }

    // Every stored byte of the conversation, so a run that changed anything at
    // all is visible.
    private async Task<string> FingerprintAsync(Guid conversationId)
    {
        await using var context = fixture.CreateContext();

        var messages = await context.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.CreatedAt)
            .Select(m => new { m.Role, m.Content, m.EncryptedContent, m.ContainsCrisisPointer })
            .ToListAsync();

        var conversation = await context.Conversations
            .AsNoTracking()
            .Where(c => c.Id == conversationId)
            .Select(c => new { c.Summary, c.EncryptedSummary, c.SummaryUpTo })
            .SingleAsync();

        var parts = messages
            .Select(m => string.Join(
                '/',
                m.Role,
                m.Content ?? "-",
                m.EncryptedContent is null ? "-" : Convert.ToHexString(m.EncryptedContent),
                m.ContainsCrisisPointer))
            .Append(string.Join(
                '/',
                conversation.Summary ?? "-",
                conversation.EncryptedSummary is null ? "-" : Convert.ToHexString(conversation.EncryptedSummary),
                conversation.SummaryUpTo?.ToString() ?? "-"));

        return string.Join('\n', parts);
    }
}
