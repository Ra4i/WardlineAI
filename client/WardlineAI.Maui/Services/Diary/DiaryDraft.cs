using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.Diary;

public sealed class DiaryDraft
{
    [JsonPropertyName("clientEntryId")]
    public string ClientEntryId { get; set; } = Guid.NewGuid().ToString();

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

    [JsonPropertyName("readyToSend")]
    public bool ReadyToSend { get; set; }

    [JsonPropertyName("lastError")]
    public string? LastError { get; set; }

    [JsonPropertyName("savedAt")]
    public DateTimeOffset SavedAt { get; set; }

    [JsonIgnore]
    public bool IsComplete =>
        Mood is { } mood && DiaryScales.IsPlausibleMood(mood)
        && Craving is { } craving && DiaryScales.IsPlausibleCraving(craving)
        && UsedToday is not null;

    [JsonIgnore]
    public bool IsEmpty =>
        Mood is null
        && Craving is null
        && UsedToday is null
        && Triggers.Count == 0
        && WhatHelped.Count == 0
        && string.IsNullOrWhiteSpace(Note);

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
