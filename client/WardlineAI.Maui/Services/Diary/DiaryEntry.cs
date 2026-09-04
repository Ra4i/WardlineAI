using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.Diary;

// Mirrors the API's diary contracts.

public sealed record DiaryEntry(
    [property: JsonPropertyName("entryId")] string EntryId,
    [property: JsonPropertyName("entryDate")] DateOnly EntryDate,
    [property: JsonPropertyName("mood")] int Mood,
    [property: JsonPropertyName("craving")] int Craving,
    [property: JsonPropertyName("usedToday")] bool UsedToday,
    [property: JsonPropertyName("triggers")] IReadOnlyList<string> Triggers,
    [property: JsonPropertyName("whatHelped")] IReadOnlyList<string> WhatHelped,
    [property: JsonPropertyName("note")] string? Note,

    // Whether the API will still accept an edit. Read rather than recomputed
    // from the date, so the screen and the server agree about which day it is.
    [property: JsonPropertyName("isEditable")] bool IsEditable,

    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset UpdatedAt);

public sealed record DiaryEntryPage(
    [property: JsonPropertyName("entries")] IReadOnlyList<DiaryEntry> Entries,
    [property: JsonPropertyName("nextCursor")] string? NextCursor);

// What gets posted. Every field is required by the API except the tags, the
// note and the id — see CreateDiaryEntryRequest on the server.
public sealed record CreateDiaryEntry(
    [property: JsonPropertyName("mood")] int Mood,
    [property: JsonPropertyName("craving")] int Craving,
    [property: JsonPropertyName("usedToday")] bool UsedToday,
    [property: JsonPropertyName("triggers")] IReadOnlyList<string> Triggers,
    [property: JsonPropertyName("whatHelped")] IReadOnlyList<string> WhatHelped,
    [property: JsonPropertyName("note")] string? Note,

    // Generated once, when the draft is started, and sent unchanged on every
    // retry. This is what stops a resend storing the same evening twice.
    [property: JsonPropertyName("clientEntryId")] string ClientEntryId);

// A same-day correction. Null means "leave alone", so the screen sends what the
// user changed rather than the whole entry back.
public sealed class UpdateDiaryEntry
{
    [JsonPropertyName("mood")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Mood { get; set; }

    [JsonPropertyName("craving")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Craving { get; set; }

    [JsonPropertyName("usedToday")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? UsedToday { get; set; }

    [JsonPropertyName("triggers")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Triggers { get; set; }

    [JsonPropertyName("whatHelped")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? WhatHelped { get; set; }

    [JsonPropertyName("note")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Note { get; set; }
}

// The scales, mirrored from the API's DiaryScales so the form cannot offer a
// value the server will refuse.
public static class DiaryScales
{
    public const int MoodMin = 1;
    public const int MoodMax = 5;

    public const int CravingMin = 0;
    public const int CravingMax = 10;

    public const int MaxTags = 12;
    public const int MaxTagLength = 40;

    public static bool IsPlausibleMood(int value) => value is >= MoodMin and <= MoodMax;

    public static bool IsPlausibleCraving(int value) => value is >= CravingMin and <= CravingMax;
}
