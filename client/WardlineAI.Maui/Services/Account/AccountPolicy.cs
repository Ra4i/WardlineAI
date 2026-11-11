using System.Globalization;
using System.Text;

namespace WardlineAI.Maui.Services.Account;

// The username and password rules, so the app can tell someone their name is
// too short before a round trip rather than after it.
//
// The server is still the authority -- it re-checks everything and it alone
// knows whether a name is taken. This is a copy of its rules, and the backend
// has a drift test (AccountPolicyDriftTests) that compiles this very file and
// makes the two agree on a table of cases, so the copy cannot quietly diverge.
public static class AccountPolicy
{
    public const int MinUsernameLength = 3;
    public const int MaxUsernameLength = 32;

    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 128;

    private const char Dot = '.';
    private const char Underscore = '_';
    private const char Hyphen = '-';

    public enum UsernameProblem
    {
        None,
        Missing,
        Length,
        Characters,
        NoLetterOrDigit,
    }

    public enum PasswordProblem
    {
        None,
        Missing,
        TooShort,
        TooLong,
    }

    // Latin and Cyrillic letters, digits, and the three separators.
    public static bool IsAllowed(char character) =>
        character is >= 'a' and <= 'z'
        || character is >= 'A' and <= 'Z'
        || character is >= '0' and <= '9'
        || character is >= 'Ѐ' and <= 'ӿ'
        || character is Dot or Underscore or Hyphen;

    public static string Display(string username) =>
        username.Trim().Normalize(NormalizationForm.FormC);

    public static UsernameProblem CheckUsername(string? username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return UsernameProblem.Missing;
        }

        var trimmed = Display(username);

        if (new StringInfo(trimmed).LengthInTextElements is var length
            && (length < MinUsernameLength || length > MaxUsernameLength))
        {
            return UsernameProblem.Length;
        }

        if (!trimmed.All(IsAllowed))
        {
            return UsernameProblem.Characters;
        }

        if (trimmed.All(character => character is Dot or Underscore or Hyphen))
        {
            return UsernameProblem.NoLetterOrDigit;
        }

        return trimmed.Length > MaxUsernameLength ? UsernameProblem.Length : UsernameProblem.None;
    }

    // Nothing is trimmed: a password with a leading space was typed that way.
    public static PasswordProblem CheckPassword(string? password) => password switch
    {
        null or "" => PasswordProblem.Missing,
        { Length: < MinPasswordLength } => PasswordProblem.TooShort,
        { Length: > MaxPasswordLength } => PasswordProblem.TooLong,
        _ => PasswordProblem.None,
    };

    public static string? Explain(UsernameProblem problem) => problem switch
    {
        UsernameProblem.None => null,
        UsernameProblem.Missing => AccountLabels.UsernameRequired,
        UsernameProblem.Length => AccountLabels.UsernameLength,
        UsernameProblem.Characters => AccountLabels.UsernameCharacters,
        _ => AccountLabels.UsernameNeedsLetterOrDigit,
    };

    public static string? Explain(PasswordProblem problem) => problem switch
    {
        PasswordProblem.None => null,
        PasswordProblem.Missing => AccountLabels.PasswordRequired,
        PasswordProblem.TooShort => AccountLabels.PasswordTooShort,
        _ => AccountLabels.PasswordTooLong,
    };
}
