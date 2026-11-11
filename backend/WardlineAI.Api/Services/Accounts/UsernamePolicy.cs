using System.Globalization;
using System.Text;

namespace WardlineAI.Api.Services.Accounts;

// What a username may be, and the one place a typed one is turned into the
// value that is matched and uniquely indexed. Both the claim endpoint and the
// jury seeder go through here, so there is a single answer to "is this the same
// username".
public static class UsernamePolicy
{
    // The column width for username and normalized_username. Fixed rather than
    // taken from AccountOptions because the schema cannot follow configuration:
    // the migration has to pick a number. Configuration may narrow what is
    // accepted (AccountOptions.MaxUsernameLength), never widen it past this.
    public const int MaxStoredLength = 32;

    private const char Dot = '.';
    private const char Underscore = '_';
    private const char Hyphen = '-';

    // Latin and Cyrillic letters, digits, and the three separators. Deliberately
    // an allow-list of ranges rather than char.IsLetter, which would admit every
    // script Unicode has and with it a much larger set of characters that render
    // identically to these.
    public static bool IsAllowed(char character) =>
        character is >= 'a' and <= 'z'
        || character is >= 'A' and <= 'Z'
        || character is >= '0' and <= '9'
        // Cyrillic (U+0400-U+04FF). Bulgarian needs no more than this block.
        || character is >= 'Ѐ' and <= 'ӿ'
        || character is Dot or Underscore or Hyphen;

    // The display form: what the person typed, trimmed and Unicode-normalized,
    // with its case left alone.
    public static string Display(string username) =>
        username.Trim().Normalize(NormalizationForm.FormC);

    // The matching form. Normalize, then lower-case invariantly, then normalize
    // again: case folding can leave a string that is no longer in NFC (Turkish
    // and Greek have such characters), and a value that is indexed must not
    // depend on which of the two steps ran last.
    public static string Normalize(string username) =>
        Display(username)
            .ToLowerInvariant()
            .Normalize(NormalizationForm.FormC);

    // True with normalized set, false with a problem that is safe to return to
    // the caller: it describes the rule, never whether the name is taken.
    public static bool TryNormalize(
        string? username,
        int minLength,
        int maxLength,
        out string display,
        out string normalized,
        out string? problem)
    {
        display = string.Empty;
        normalized = string.Empty;

        if (string.IsNullOrWhiteSpace(username))
        {
            problem = "Потребителското име е задължително.";
            return false;
        }

        var trimmed = Display(username);

        var effectiveMaximum = Math.Min(maxLength, MaxStoredLength);

        // Counted in text elements, so a letter written as a base plus a
        // combining accent is one character here as it is on screen. The
        // normalized form is what is stored, and it is checked against the
        // column width separately below.
        var length = new StringInfo(trimmed).LengthInTextElements;

        if (length < minLength || length > effectiveMaximum)
        {
            problem = $"Потребителското име трябва да е между {minLength} и {effectiveMaximum} знака.";
            return false;
        }

        if (!trimmed.All(IsAllowed))
        {
            problem = "Потребителското име може да съдържа само букви, цифри и знаците . _ -";
            return false;
        }

        // A name of nothing but separators is not a name.
        if (trimmed.All(character => character is Dot or Underscore or Hyphen))
        {
            problem = "Потребителското име трябва да съдържа поне една буква или цифра.";
            return false;
        }

        var lowered = Normalize(trimmed);

        // Normalization can only lengthen a string in pathological cases, and
        // the column is fixed-width, so this is checked rather than assumed.
        if (trimmed.Length > MaxStoredLength || lowered.Length > MaxStoredLength)
        {
            problem = $"Потребителското име трябва да е между {minLength} и {effectiveMaximum} знака.";
            return false;
        }

        display = trimmed;
        normalized = lowered;
        problem = null;

        return true;
    }
}
