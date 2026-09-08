namespace WardlineAI.Maui.Services.Gamification;

// Fully qualified for the same reason as DevicePreferencesConsentStore:
// WardlineAI.Maui.Services.Preferences shadows the bare "Preferences" name.
public sealed class DevicePreferencesSeenBadgesStore : ISeenBadgesStore
{
    private const string Key = "wardlineai.gamification.celebrated_badges";

    public IReadOnlySet<string> SeenCodes =>
        (Microsoft.Maui.Storage.Preferences.Default.Get(Key, string.Empty))
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet(StringComparer.Ordinal);

    public void MarkSeen(IEnumerable<string> codes)
    {
        var updated = SeenCodes.Union(codes, StringComparer.Ordinal);

        Microsoft.Maui.Storage.Preferences.Default.Set(Key, string.Join(',', updated));
    }
}
