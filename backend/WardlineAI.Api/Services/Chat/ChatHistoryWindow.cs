namespace WardlineAI.Api.Services.Chat;

// Turns the conversation's latest stored messages into history a chat model
// accepts: oldest first, starting with the user, strictly alternating, and
// ending with the user's new message. Two messages in a row from one side
// (a reply that failed, say) are merged rather than dropped.
public static class ChatHistoryWindow
{
    public const string Ellipsis = "…";

    public static IReadOnlyList<ChatTurnMessage> Build(
        IReadOnlyList<StoredMessage> chronological, int maxMessageChars)
    {
        var turns = new List<ChatTurnMessage>();

        foreach (var message in chronological)
        {
            if (message.Role is not (MessageRoles.User or MessageRoles.Assistant)
                || string.IsNullOrWhiteSpace(message.Content))
            {
                continue;
            }

            // The model answers the user, so history may not open with a reply.
            if (turns.Count == 0 && message.Role != MessageRoles.User)
            {
                continue;
            }

            var content = Cap(message.Content.Trim(), maxMessageChars);

            if (turns.Count > 0 && turns[^1].Role == message.Role)
            {
                turns[^1] = turns[^1] with { Content = turns[^1].Content + "\n\n" + content };
            }
            else
            {
                turns.Add(new ChatTurnMessage(message.Role, content));
            }
        }

        while (turns.Count > 0 && turns[^1].Role != MessageRoles.User)
        {
            turns.RemoveAt(turns.Count - 1);
        }

        return turns;
    }

    // Keeps the start: people usually say what a message is about first.
    public static string Cap(string content, int maxChars) =>
        content.Length <= maxChars ? content : content[..(maxChars - Ellipsis.Length)] + Ellipsis;
}
