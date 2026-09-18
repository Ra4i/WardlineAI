namespace WardlineAI.Maui.Services;

// Mirrors WardlineAI.Api.Entities.UserPreferences. The API always returns the
// complete set, so every property is non-nullable and the defaults here match
// the server's — they are only ever seen before the first GET lands.
public sealed class UserPreferences : IEquatable<UserPreferences>
{
    public bool NotificationsEnabled { get; init; } = true;

    public bool SafeModeDefault { get; init; }

    public bool AppLockEnabled { get; init; }

    public string Language { get; init; } = Languages.Bulgarian;

    public bool Equals(UserPreferences? other) =>
        other is not null
        && EqualityComparer<bool>.Default.Equals(NotificationsEnabled, other.NotificationsEnabled)
        && EqualityComparer<bool>.Default.Equals(SafeModeDefault, other.SafeModeDefault)
        && EqualityComparer<bool>.Default.Equals(AppLockEnabled, other.AppLockEnabled)
        && EqualityComparer<string>.Default.Equals(Language, other.Language);

    public override bool Equals(object? obj) => Equals(obj as UserPreferences);

    public override int GetHashCode() => HashCode.Combine(NotificationsEnabled, SafeModeDefault, AppLockEnabled, Language);

    public override string ToString() =>
        $"UserPreferences {{ NotificationsEnabled = {NotificationsEnabled}, SafeModeDefault = {SafeModeDefault}, AppLockEnabled = {AppLockEnabled}, Language = {Language} }}";

    public static bool operator ==(UserPreferences? left, UserPreferences? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(UserPreferences? left, UserPreferences? right) => !(left == right);
}

public static class Languages
{
    public const string Bulgarian = "bg";
    public const string English = "en";

    public static IReadOnlyList<string> All { get; } = [Bulgarian, English];

    // -1 when the stored language is one this build does not know about, so
    // the caller can fall back rather than crash a picker.
    public static int IndexOf(string? language)
    {
        for (var index = 0; index < All.Count; index++)
        {
            if (All[index] == language)
            {
                return index;
            }
        }

        return -1;
    }

    // Display names stay untranslated: each is written in the language it names,
    // which is what a language picker should show regardless of the current UI
    // language.
    public static string DisplayNameOf(string language) => language switch
    {
        Bulgarian => "Български",
        English => "English",
        _ => language,
    };
}
