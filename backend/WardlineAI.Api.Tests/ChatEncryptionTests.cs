using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WardlineAI.Api.Data;
using WardlineAI.Api.Services.Chat;
using static WardlineAI.Api.Tests.ChatHubHarness;

namespace WardlineAI.Api.Tests;

// Chat messages and the rolling summary are stored as ciphertext. These tests
// read the raw column values, not the API, to prove it, and cover the two
// database-level queries that had to change because content is no longer
// readable in SQL.
[Collection(nameof(PostgresCollection))]
public class ChatEncryptionTests(PostgresFixture fixture)
{
    private const string First = "Скарах се с майка ми и ми е много тежко.";

    private const string Second = "Утре имам контролно по математика.";

    private const string Reply = "Разбирам те. Разкажи ми повече.";

    private const string Summary = "Потребителят се скарал с майка си и има контролно.";

    // --- round trip ------------------------------------------------------------------

    [Fact]
    public async Task A_conversation_comes_back_from_history_exactly_as_it_was_sent()
    {
        using var factory = CreateFactory();
        var (token, _) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, First);
        await SendAsync(connection, Second);

        var history = await HistoryAsync(connection);

        Assert.Equal(
            [
                (MessageRoles.User, First),
                (MessageRoles.Assistant, Reply),
                (MessageRoles.User, Second),
                (MessageRoles.Assistant, Reply),
            ],
            history.Select(message => (message.Role, message.Content)).ToList());

        // Still in order after a fresh connection: the ordering is by
        // created_at, which encryption does not touch.
        await using var reopened = await ConnectedAsync(factory, token);

        Assert.Equal(
            history.Select(message => message.CreatedAt).ToList(),
            (await HistoryAsync(reopened)).Select(message => message.CreatedAt).ToList());
    }

    [Fact]
    public async Task The_same_message_sent_twice_is_stored_as_different_bytes()
    {
        using var factory = CreateFactory();
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, First);
        await SendAsync(connection, First);

        var stored = await UserMessageBytesAsync(userId);

        Assert.Equal(2, stored.Count);
        Assert.NotEqual(Convert.ToHexString(stored[0]), Convert.ToHexString(stored[1]));
    }

    // --- what is stored ---------------------------------------------------------------

    [Fact]
    public async Task No_column_of_messages_or_conversations_holds_the_text_after_a_turn()
    {
        using var factory = CreateFactory();
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, First);
        await StoreSummaryAsync(factory, userId);

        // Whole messages and single distinctive words, so a partial write
        // would be caught too.
        string[] needles =
        [
            First, Reply, Summary, "майка", "тежко", "контролно", "Разбирам", "скарал",
        ];

        await using var context = fixture.CreateContext();

        // EF1002: the table and column names come from information_schema,
        // not from any input, and the text searched for stays a parameter.
#pragma warning disable EF1002
        foreach (var (table, column, type) in await ColumnsAsync(context))
        {
            foreach (var needle in needles)
            {
                // Every column cast to text: the plaintext columns, and any
                // column added later, are all swept.
                var asText = await context.Database
                    .SqlQueryRaw<long>(
                        $$"""SELECT count(*) AS "Value" FROM {{table}} WHERE {{column}}::text LIKE {0}""",
                        $"%{needle}%")
                    .SingleAsync();

                Assert.True(asText == 0, $"{table}.{column} holds the text '{needle}'.");

                if (type != "bytea")
                {
                    continue;
                }

                // A bytea cast to text is hex, which would hide the text, so
                // the raw bytes are searched for its UTF-8 encoding as well.
                var asBytes = await context.Database
                    .SqlQueryRaw<long>(
                        $$"""
                        SELECT count(*) AS "Value" FROM {{table}}
                        WHERE {{column}} IS NOT NULL AND position(convert_to({0}, 'UTF8') in {{column}}) > 0
                        """,
                        needle)
                    .SingleAsync();

                Assert.True(asBytes == 0, $"{table}.{column} holds the UTF-8 bytes of '{needle}'.");
            }
        }
#pragma warning restore EF1002
    }

    [Fact]
    public async Task The_encrypted_columns_are_bytea_and_hold_the_text_that_reads_back()
    {
        using var factory = CreateFactory();
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, First);
        await StoreSummaryAsync(factory, userId);

        await using var context = fixture.CreateContext();

        Assert.Equal("bytea", await ColumnTypeAsync(context, "messages", "encrypted_content"));
        Assert.Equal("bytea", await ColumnTypeAsync(context, "conversations", "encrypted_summary"));

        var message = await context.Messages
            .AsNoTracking()
            .Where(m => m.Conversation.UserId == userId && m.Role == MessageRoles.User)
            .SingleAsync();

        var conversation = await context.Conversations
            .AsNoTracking()
            .SingleAsync(c => c.UserId == userId);

        Assert.NotNull(message.EncryptedContent);
        Assert.NotNull(conversation.EncryptedSummary);
        Assert.Equal(First, TestEncryption.ContentOf(message));
        Assert.Equal(Summary, TestEncryption.SummaryOf(conversation));
    }

    // The plaintext columns are kept for one release so an upgrade can be
    // rolled back, and are nullable because nothing writes them any more.
    [Fact]
    public async Task The_plaintext_columns_are_still_there_nullable_and_left_empty()
    {
        using var factory = CreateFactory();
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, First);
        await StoreSummaryAsync(factory, userId);

        await using var context = fixture.CreateContext();

        Assert.Equal("YES", await NullabilityAsync(context, "messages", "content"));
        Assert.Equal("YES", await NullabilityAsync(context, "conversations", "summary"));

        Assert.Equal(0, await CountAsync(context, "SELECT count(*) AS \"Value\" FROM messages WHERE content IS NOT NULL"));
        Assert.Equal(
            0,
            await CountAsync(context, "SELECT count(*) AS \"Value\" FROM conversations WHERE summary IS NOT NULL"));
    }

    // --- the queries that could no longer read content -------------------------------

    // The crisis pointer's cooldown used to read the last replies and test
    // their text. It reads contains_crisis_pointer now, and the flag has to
    // mean exactly what the text did.
    [Fact]
    public async Task The_crisis_pointer_flag_says_what_the_reply_text_would_have_said()
    {
        using var factory = CreateFactory(FakeAiService.ClassifyingEmotion(EmotionTags.CrisisRisk));
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, "Не ми се живее така");
        await SendAsync(connection, "добре");
        await SendAsync(connection, "ok");

        await using var context = fixture.CreateContext();

        var replies = await context.Messages
            .AsNoTracking()
            .Where(m => m.Conversation.UserId == userId && m.Role == MessageRoles.Assistant)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync();

        Assert.Equal(3, replies.Count);
        Assert.Contains(replies, reply => reply.ContainsCrisisPointer);

        foreach (var reply in replies)
        {
            Assert.Equal(
                CrisisSafety.ContainsPointer(TestEncryption.ContentOf(reply)),
                reply.ContainsCrisisPointer);
        }
    }

    // Proves the decision is made from the column and not from the text: with
    // the flag cleared behind the service's back the pointer comes back, and
    // with it set on a reply that has none the pointer is held.
    [Fact]
    public async Task The_pointer_cooldown_reads_the_flag_and_not_the_reply_text()
    {
        using var factory = CreateFactory(FakeAiService.ClassifyingEmotion(EmotionTags.CrisisRisk));
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        var first = await SendAsync(connection, "Не ми се живее така");
        var held = await SendAsync(connection, "добре");

        Assert.True(CrisisSafety.ContainsPointer(first.ReplyText));
        Assert.False(CrisisSafety.ContainsPointer(held.ReplyText));

        await SetPointerFlagAsync(userId, value: false);

        var shownAgain = await SendAsync(connection, "все още ми е тежко");

        Assert.True(CrisisSafety.ContainsPointer(shownAgain.ReplyText));

        await SetPointerFlagAsync(userId, value: true);

        var heldAgain = await SendAsync(connection, "и днес е същото");

        Assert.False(CrisisSafety.ContainsPointer(heldAgain.ReplyText));
    }

    // The summary worker used to filter the batch in SQL on the messages it
    // measures. It reads a decrypted range now; the batch it folds and the
    // summary it stores must be unchanged.
    [Fact]
    public async Task The_summary_worker_still_folds_the_oldest_unsummarized_messages()
    {
        var ai = FakeAiService.ClassifyingEmotion(EmotionTags.Neutral)
            .ThenChatting(FakeAiService.Chatting(Reply))
            .ThenSummarizing(FakeAiService.Summarizing(Summary));

        // A window of 2 and a threshold of 1: after three turns the oldest
        // exchange has fallen out of the window and is due to be summarized.
        using var factory = CreateFactory(ai, overrides: new Dictionary<string, string?>
        {
            ["Chat:HistoryWindow"] = "2",
            ["Chat:SummarizeThreshold"] = "1",
        });

        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, First);
        await SendAsync(connection, Second);
        await SendAsync(connection, "И третото съобщение.");

        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ConversationSummaryService>()
            .SummarizeIfDueAsync(await ConversationIdAsync(userId), CancellationToken.None);

        await using var context = fixture.CreateContext();
        var conversation = await context.Conversations.AsNoTracking().SingleAsync(c => c.UserId == userId);

        // The batch the worker sent is the oldest exchange, in order, as text.
        var sent = ai.LastSummarizeRequest().GetProperty("messages");

        Assert.Equal(First, sent[0].GetProperty("content").GetString());
        Assert.Equal(MessageRoles.User, sent[0].GetProperty("role").GetString());
        Assert.Equal(Summary, TestEncryption.SummaryOf(conversation));
        Assert.NotNull(conversation.SummaryUpTo);
    }

    // --- the wrong key ----------------------------------------------------------------

    [Fact]
    public async Task History_on_the_wrong_key_version_fails_with_the_specific_exception_and_leaks_nothing()
    {
        using var written = CreateFactory();
        var (token, userId) = await SignedInAsync(written);
        await using var writing = await ConnectedAsync(written, token);

        await SendAsync(writing, First);

        using var reading = CreateFactory(keyVersion: TestEncryption.KeyVersion + 1);
        var conversationId = await ConversationIdAsync(userId);

        // The existing specific exception, naming the versions and nothing else.
        using var scope = reading.Services.CreateScope();
        var chat = scope.ServiceProvider.GetRequiredService<ChatService>();

        var exception = await Assert.ThrowsAsync<DecryptionException>(
            () => chat.HistoryAsync(conversationId, CancellationToken.None));

        Assert.Contains("key version", exception.Message, StringComparison.OrdinalIgnoreCase);

        // The client's own calm failure: GetHistory faults instead of
        // returning a wrong or empty conversation, and ChatPage turns that
        // into the "history failed" card with its retry.
        await using var connection = await ConnectedAsync(reading, token);

        var failure = await Assert.ThrowsAsync<HubException>(() => HistoryAsync(connection));

        foreach (var text in new[] { exception.Message, exception.ToString(), failure.Message })
        {
            Assert.DoesNotContain("майка", text, StringComparison.Ordinal);
            Assert.DoesNotContain(First, text, StringComparison.Ordinal);
            Assert.DoesNotContain(TestEncryption.Key, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task A_turn_on_the_wrong_key_version_ends_in_an_error_and_not_a_reply()
    {
        using var written = CreateFactory();
        var (token, _) = await SignedInAsync(written);
        await using var writing = await ConnectedAsync(written, token);

        await SendAsync(writing, First);

        using var reading = CreateFactory(keyVersion: TestEncryption.KeyVersion + 1);
        await using var connection = await ConnectedAsync(reading, token);

        // The history that goes into the prompt cannot be decrypted, so the
        // stream faults. The client's SendMessageAsync catches that and
        // returns ChatTurn.Error(), which is the calm "reply failed" card.
        await Assert.ThrowsAnyAsync<Exception>(() => SendAsync(connection, "и сега?"));
    }

    [Fact]
    public async Task A_corrupted_message_fails_the_same_way_as_a_wrong_key()
    {
        using var factory = CreateFactory();
        var (token, userId) = await SignedInAsync(factory);
        await using var connection = await ConnectedAsync(factory, token);

        await SendAsync(connection, First);
        await FlipLastContentByteAsync(userId);

        await using var reopened = await ConnectedAsync(factory, token);

        await Assert.ThrowsAsync<HubException>(() => HistoryAsync(reopened));
    }

    // --- helpers ----------------------------------------------------------------------

    private WardlineApiFactory CreateFactory(
        FakeAiService? ai = null, int? keyVersion = null, Dictionary<string, string?>? overrides = null)
    {
        ai ??= FakeAiService.ClassifyingEmotion(EmotionTags.Neutral)
            .ThenChatting(FakeAiService.Chatting(Reply));

        overrides = overrides is null ? [] : new Dictionary<string, string?>(overrides);

        if (keyVersion is not null)
        {
            overrides["Encryption:KeyVersion"] = keyVersion.Value.ToString();
        }

        return new WardlineApiFactory(
            connectionString: fixture.ConnectionString,
            aiHandler: ai,
            configurationOverrides: overrides.Count == 0 ? null : overrides);
    }

    private async Task<Guid> ConversationIdAsync(Guid userId)
    {
        await using var context = fixture.CreateContext();

        return await context.Conversations
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => c.Id)
            .SingleAsync();
    }

    private async Task<List<byte[]>> UserMessageBytesAsync(Guid userId)
    {
        await using var context = fixture.CreateContext();

        return await context.Messages
            .AsNoTracking()
            .Where(m => m.Conversation.UserId == userId && m.Role == MessageRoles.User)
            .OrderBy(m => m.CreatedAt)
            .Select(m => m.EncryptedContent!)
            .ToListAsync();
    }

    // Writes a summary the way the summary worker does, through the service
    // that owns the encryption.
    private static async Task StoreSummaryAsync(WardlineApiFactory factory, Guid userId)
    {
        using var scope = factory.Services.CreateScope();

        var database = scope.ServiceProvider.GetRequiredService<WardlineDbContext>();
        var chat = scope.ServiceProvider.GetRequiredService<ChatService>();

        var conversation = await database.Conversations.SingleAsync(c => c.UserId == userId);

        chat.SetSummary(conversation, Summary);

        await database.SaveChangesAsync();
    }

    private async Task SetPointerFlagAsync(Guid userId, bool value)
    {
        await using var context = fixture.CreateContext();

        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE messages SET contains_crisis_pointer = {value}
            WHERE role = 'assistant'
              AND conversation_id IN (SELECT id FROM conversations WHERE user_id = {userId})
            """);
    }

    // Damages the stored value in the database itself, as disk or tampering
    // would. (Changing the array in place through EF is not noticed by change
    // tracking.)
    private async Task FlipLastContentByteAsync(Guid userId)
    {
        await using var context = fixture.CreateContext();

        var changed = await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE messages
            SET encrypted_content = set_byte(encrypted_content, octet_length(encrypted_content) - 1,
                                             get_byte(encrypted_content, octet_length(encrypted_content) - 1) # 255)
            WHERE role = 'user'
              AND conversation_id IN (SELECT id FROM conversations WHERE user_id = {userId})
            """);

        Assert.Equal(1, changed);
    }

    private static async Task<List<(string Table, string Column, string Type)>> ColumnsAsync(WardlineDbContext context)
    {
        var rows = await context.Database
            .SqlQuery<string>(
                $"""
                SELECT table_name || '|' || column_name || '|' || data_type AS "Value"
                FROM information_schema.columns
                WHERE table_schema = 'public' AND table_name IN ('messages', 'conversations')
                ORDER BY table_name, column_name
                """)
            .ToListAsync();

        Assert.NotEmpty(rows);

        return [.. rows.Select(row => row.Split('|')).Select(parts => (parts[0], parts[1], parts[2]))];
    }

    private static async Task<string> ColumnTypeAsync(WardlineDbContext context, string table, string column) =>
        await context.Database
            .SqlQuery<string>(
                $"""
                SELECT data_type AS "Value" FROM information_schema.columns
                WHERE table_schema = 'public' AND table_name = {table} AND column_name = {column}
                """)
            .SingleAsync();

    private static async Task<string> NullabilityAsync(WardlineDbContext context, string table, string column) =>
        await context.Database
            .SqlQuery<string>(
                $"""
                SELECT is_nullable AS "Value" FROM information_schema.columns
                WHERE table_schema = 'public' AND table_name = {table} AND column_name = {column}
                """)
            .SingleAsync();

    private static async Task<long> CountAsync(WardlineDbContext context, string sql) =>
        await context.Database.SqlQueryRaw<long>(sql).SingleAsync();

}
