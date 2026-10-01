namespace WardlineAI.Maui.Services.Chat;

// Presentation-only reading of a stored or streamed reply. The backend appends
// its 112 crisis pointer as the last paragraph, after a blank line, or sends it
// alone; this separates that paragraph so the page can draw it as its own card.
// It does not decide whether a crisis happened: detection stays in the backend.
public static class ChatMessageParts
{
    private const string Separator = "\n\n";

    public static (string Body, string? Pointer) Split(string content)
    {
        var text = content.TrimEnd();
        var cut = text.LastIndexOf(Separator, StringComparison.Ordinal);
        var tail = cut < 0 ? text : text[(cut + Separator.Length)..];

        if (!tail.Contains("112", StringComparison.Ordinal))
        {
            return (content, null);
        }

        return (cut < 0 ? string.Empty : text[..cut].TrimEnd(), tail.Trim());
    }
}
