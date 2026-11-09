using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

public class ChatHistoryWindowTests
{
    private static readonly DateTimeOffset Start = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Messages_keep_their_order_and_roles()
    {
        var window = ChatHistoryWindow.Build(
            [User(0, "Кучето ми е Рекс"), Assistant(1, "Хубаво име!"), User(2, "Как се казва кучето ми?")],
            maxMessageChars: 2000);

        Assert.Equal(
            [
                new ChatTurnMessage("user", "Кучето ми е Рекс"),
                new ChatTurnMessage("assistant", "Хубаво име!"),
                new ChatTurnMessage("user", "Как се казва кучето ми?"),
            ],
            window);
    }

    [Fact]
    public void A_window_that_opens_on_a_reply_starts_at_the_next_user_message()
    {
        var window = ChatHistoryWindow.Build(
            [Assistant(0, "…край на стар отговор"), User(1, "Здравей"), Assistant(2, "Здрасти!"), User(3, "Как си?")],
            maxMessageChars: 2000);

        Assert.Equal("user", window[0].Role);
        Assert.Equal("Здравей", window[0].Content);
        Assert.Equal(3, window.Count);
    }

    [Fact]
    public void Two_user_messages_in_a_row_are_merged_so_roles_alternate()
    {
        // A failed reply leaves two user messages back to back.
        var window = ChatHistoryWindow.Build(
            [User(0, "Първо"), Assistant(1, "Отговор"), User(2, "Без отговор"), User(3, "Ехо?")],
            maxMessageChars: 2000);

        Assert.Equal(["user", "assistant", "user"], window.Select(turn => turn.Role));
        Assert.Equal("Без отговор\n\nЕхо?", window[^1].Content);
    }

    [Fact]
    public void Roles_strictly_alternate_and_the_window_ends_with_the_user()
    {
        var window = ChatHistoryWindow.Build(
            [User(0, "a"), User(1, "b"), Assistant(2, "c"), Assistant(3, "d"), User(4, "e"), Assistant(5, "f")],
            maxMessageChars: 2000);

        for (var i = 0; i < window.Count; i++)
        {
            Assert.Equal(i % 2 == 0 ? "user" : "assistant", window[i].Role);
        }

        Assert.Equal("user", window[^1].Role);
    }

    [Fact]
    public void A_long_message_is_cut_to_the_configured_length()
    {
        var window = ChatHistoryWindow.Build([User(0, new string('а', 5000))], maxMessageChars: 100);

        Assert.Equal(100, window[0].Content.Length);
        Assert.EndsWith(ChatHistoryWindow.Ellipsis, window[0].Content);
    }

    [Fact]
    public void Blank_messages_are_left_out()
    {
        var window = ChatHistoryWindow.Build([User(0, "   "), User(1, "Здравей")], maxMessageChars: 2000);

        Assert.Equal([new ChatTurnMessage("user", "Здравей")], window);
    }

    // Build works on decrypted messages now: ChatService hands it StoredMessage
    // so nothing above it can read plaintext off a tracked entity.
    private static StoredMessage User(int minute, string content) =>
        At(minute, MessageRoles.User, content);

    private static StoredMessage Assistant(int minute, string content) =>
        At(minute, MessageRoles.Assistant, content);

    private static StoredMessage At(int minute, string role, string content) =>
        new(role, content, Start.AddMinutes(minute));
}
