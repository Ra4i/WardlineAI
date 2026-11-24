using System.Globalization;
using System.Text.RegularExpressions;

namespace WardlineAI.Api.Services.PeerChat;

public enum PeerMessageProblem
{
    None,
    Empty,
    TooLong,
    InvalidCharacters,
    Link,
    Email,
    PhoneNumber,
}

// What may be posted in the room. The point is that nobody can use it to hand
// out a way to reach them outside the app (a link, an address, a number) or to
// send something that is not text. Plain text only: the app draws it as text,
// and the server refuses control characters rather than trying to clean them.
public static partial class PeerMessagePolicy
{
    // The explanations are shown to the person as they are, so they are in
    // Bulgarian and say what to do instead.
    public static string Explain(PeerMessageProblem problem, int maxLength) => problem switch
    {
        PeerMessageProblem.Empty => "Напиши съобщение, преди да го изпратиш.",
        PeerMessageProblem.TooLong => $"Съобщението е твърде дълго. Най-много {maxLength} знака.",
        PeerMessageProblem.InvalidCharacters => "Съобщението съдържа знаци, които не се поддържат. Пиши само обикновен текст.",
        PeerMessageProblem.Link => "Не можеш да споделяш връзки (линкове). Опиши с думи.",
        PeerMessageProblem.Email => "Не можеш да споделяш имейл адреси. Чатът е без лични данни.",
        PeerMessageProblem.PhoneNumber => "Не можеш да споделяш телефонни номера. Чатът е без лични данни.",
        _ => string.Empty,
    };

    // Returns the text to store (trimmed) or the first problem found.
    public static PeerMessageProblem Check(string? text, int maxLength, out string trimmed)
    {
        trimmed = text?.Trim() ?? string.Empty;

        if (trimmed.Length == 0)
        {
            return PeerMessageProblem.Empty;
        }

        if (trimmed.Length > maxLength)
        {
            return PeerMessageProblem.TooLong;
        }

        foreach (var character in trimmed)
        {
            if (IsRefused(character))
            {
                return PeerMessageProblem.InvalidCharacters;
            }
        }

        if (EmailPattern().IsMatch(trimmed))
        {
            return PeerMessageProblem.Email;
        }

        if (LinkPattern().IsMatch(trimmed))
        {
            return PeerMessageProblem.Link;
        }

        if (PhonePattern().IsMatch(trimmed))
        {
            return PeerMessageProblem.PhoneNumber;
        }

        return PeerMessageProblem.None;
    }

    // Control characters other than a line break or a tab, the bidirectional
    // overrides that can make text read differently from how it is stored, and
    // the zero-width space. Emoji joiners and variation selectors stay.
    private static bool IsRefused(char character)
    {
        if (character is '\n' or '\r' or '\t')
        {
            return false;
        }

        if (char.IsControl(character))
        {
            return true;
        }

        return character is '\u200B' or '\u2028' or '\u2029'
            || character is >= '\u202A' and <= '\u202E'
            || character is >= '\u2066' and <= '\u2069'
            || CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.PrivateUse;
    }

    [GeneratedRegex(@"[\p{L}\p{N}._%+\-]+@[\p{L}\p{N}\-]+", RegexOptions.CultureInvariant)]
    private static partial Regex EmailPattern();

    // A scheme, "www.", or a name ending in a common top-level domain. The
    // list is short on purpose: a longer one starts to catch ordinary words
    // glued to a full stop.
    [GeneratedRegex(
        @"(?:[a-z][a-z0-9+.\-]*://|\bwww\.|\b[\p{L}\p{N}\-]+(?:\.[\p{L}\p{N}\-]+)*\.(?:com|net|org|info|bg|eu|io|me|co|ru|ly|gl|gg|xyz|app|dev|site|online|link|click|top|tk|ml|cc|tv|to)\b)",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex LinkPattern();

    // Seven or more digits in a row, allowing up to two spaces, dashes, dots
    // or brackets between digits, so "0888 123 456", "+359 88-123-4567" and "(02)9876543"
    // are all caught. It also catches seven digits in separate small numbers
    // ("13 14 15 16"); that is the price of a rule that cannot be dodged by
    // spacing the number out.
    [GeneratedRegex(@"\d(?:[\s\-.()]{0,2}\d){6,}", RegexOptions.CultureInvariant)]
    private static partial Regex PhonePattern();
}
