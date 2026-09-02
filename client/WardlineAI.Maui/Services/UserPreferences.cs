using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services;

// Mirrors WardlineAI.Api.Entities.UserPreferences. The API always returns the
// complete set, so every property is non-nullable and the defaults here match
// the server's — they are only ever seen before the first GET lands.
public sealed record UserPreferences
{
    [JsonPropertyName("notificationsEnabled")]
    public bool NotificationsEnabled { get; init; } = true;

    [JsonPropertyName("safeModeDefault")]
    public bool SafeModeDefault { get; init; }

    [JsonPropertyName("appLockEnabled")]
    public bool AppLockEnabled { get; init; }

    [JsonPropertyName("language")]
    public string Language { get; init; } = Languages.Bulgarian;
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
