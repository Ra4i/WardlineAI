using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.Diary;

// An entry the user is part-way through, or has finished but the server has not
// accepted yet.
//
// This is the whole answer to "the app was killed mid-entry" and to "there was
// no signal when they pressed save". It is written to local storage on every
// change, so what survives a crash is what was on screen; and it is kept after
// a failed send rather than discarded, so a bad connection costs a retry rather
// than the evening someone just described.
//
// Mutable, and deliberately so — it is the form's state as well as what gets
// persisted, and keeping one object for both is what makes "what is on screen
// is what is saved" true by construction rather than by remembering to copy.
public sealed class DiaryDraft
{
    // Generated once, when the draft is started, and never regenerated.
    //
    // The server treats it as an idempotency key, so every retry of this draft
    // resolves to the same row. Regenerating it on retry would defeat the whole
    // arrangement, which is why nothing here has a setter that is used.
    [JsonPropertyName("clientEntryId")]
    public string ClientEntryId { get; set; } = Guid.NewGuid().ToString();

    // Null until answered. The form starts with nothing chosen for all three:
    // a diary that opens with a mood already selected collects the default far
    // more often than it collects the truth.
    [JsonPropertyName("mood")]
    public int? Mood { get; set; }

    [JsonPropertyName("craving")]
    public int? Craving { get; set; }

    [JsonPropertyName("usedToday")]
    public bool? UsedToday { get; set; }

    [JsonPropertyName("triggers")]
    public List<string> Triggers { get; set; } = [];

    [JsonPropertyName("whatHelped")]
    public List<string> WhatHelped { get; set; } = [];

    [JsonPropertyName("note")]
    public string? Note { get; set; }

    // Set when the user presses save. Until then the draft is only a recovery
    // copy and the sync pass leaves it alone — an entry half-written on a train
    // is not something to send.
    [JsonPropertyName("readyToSend")]
    public bool ReadyToSend { get; set; }

    // Why the last send failed, when the failure was one retrying cannot fix.
    //
    // A draft in this state is kept, not dropped: the server refused it, so it
    // needs a person to change something, and deleting it would take the entry
    // with it. The screen shows this and lets them fix it.
    [JsonPropertyName("lastError")]
    public string? LastError { get; set; }

    [JsonPropertyName("savedAt")]
    public DateTimeOffset SavedAt { get; set; }

    // Whether every required answer is present. The tags and the note are
    // optional; the three the API insists on are not.
    [JsonIgnore]
    public bool IsComplete =>
        Mood is { } mood && DiaryScales.IsPlausibleMood(mood)
        && Craving is { } craving && DiaryScales.IsPlausibleCraving(craving)
        && UsedToday is not null;

    // Whether anything has been entered at all. An untouched draft is not worth
    // keeping on disk, and not worth warning anyone about.
    [JsonIgnore]
    public bool IsEmpty =>
        Mood is null
        && Craving is null
        && UsedToday is null
        && Triggers.Count == 0
        && WhatHelped.Count == 0
        && string.IsNullOrWhiteSpace(Note);

    // The request body, or null if the draft is not answerable yet.
    //
    // Returns null rather than throwing because "not finished" is the ordinary
    // state of a draft, not an error the caller should have to catch.
    public CreateDiaryEntry? ToRequest() =>
        IsComplete
            ? new CreateDiaryEntry(
                Mood!.Value,
                Craving!.Value,
                UsedToday!.Value,
                [.. Triggers],
                [.. WhatHelped],
                string.IsNullOrWhiteSpace(Note) ? null : Note.Trim(),
                ClientEntryId)
            : null;

    // Adds a tag if it is new, non-empty and there is room.
    //
    // Returns whether it was added, so the screen can leave the text box alone
    // when it was not — silently swallowing what someone typed is worse than
    // doing nothing visible.
    public static bool TryAddTag(List<string> tags, string? tag)
    {
        var trimmed = tag?.Trim();

        if (string.IsNullOrEmpty(trimmed)
            || trimmed.Length > DiaryScales.MaxTagLength
            || tags.Count >= DiaryScales.MaxTags
            || tags.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        tags.Add(trimmed);

        return true;
    }
}
