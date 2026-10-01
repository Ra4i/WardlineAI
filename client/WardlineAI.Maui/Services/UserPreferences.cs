namespace WardlineAI.Maui.Services;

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

    public static string DisplayNameOf(string language) => language switch
    {
        Bulgarian => "Български",
        English => "English",
        _ => language,
    };
}
