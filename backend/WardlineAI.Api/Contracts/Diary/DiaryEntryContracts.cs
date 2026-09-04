using System.Text.Json.Serialization;

namespace WardlineAI.Api.Contracts.Diary;

// The diary's wire contracts.
//
// Every field on the create request is nullable and checked in the controller
// rather than with attributes, so a missing mood and an implausible one produce
// the same shaped 400 with a message naming the field — see
// DiaryEntriesController.

// Creating a day's entry.
//
// There is no entryDate: the server stamps the day in UTC. A client-supplied
// date is a client-supplied past, and "same-day edit only" would then be a rule
// the client could opt out of. See JournalEntry.EntryDate.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateDiaryEntryRequest
{
    [JsonPropertyName("mood")]
    public int? Mood { get; set; }

    [JsonPropertyName("craving")]
    public int? Craving { get; set; }

    [JsonPropertyName("usedToday")]
    public bool? UsedToday { get; set; }

    [JsonPropertyName("triggers")]
    public List<string?>? Triggers { get; set; }

    [JsonPropertyName("whatHelped")]
    public List<string?>? WhatHelped { get; set; }

    [JsonPropertyName("note")]
    public string? Note { get; set; }

    // The client's own id for this entry, carried so a retry cannot store the
    // same entry twice.
    //
    // A diary is written on a phone with bad signal: the request that timed out
    // may well have been stored, and without this the retry produces a second
    // row. With it the server recognises the retry and returns the entry it
    // already has. Optional, because a caller that does not send one simply
    // gets the old behaviour.
    [JsonPropertyName("clientEntryId")]
    public string? ClientEntryId { get; set; }
}

// Editing today's entry.
//
// Every field is optional and absent means "leave alone", like the preferences
// PATCH — the client sends what the user changed. Sending nothing is a no-op
// rather than an error.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UpdateDiaryEntryRequest
{
    [JsonPropertyName("mood")]
    public int? Mood { get; set; }

    [JsonPropertyName("craving")]
    public int? Craving { get; set; }

    [JsonPropertyName("usedToday")]
    public bool? UsedToday { get; set; }

    [JsonPropertyName("triggers")]
    public List<string?>? Triggers { get; set; }

    [JsonPropertyName("whatHelped")]
    public List<string?>? WhatHelped { get; set; }

    [JsonPropertyName("note")]
    public string? Note { get; set; }
}

public sealed record DiaryEntryResponse(
    [property: JsonPropertyName("entryId")] string EntryId,
    [property: JsonPropertyName("entryDate")] DateOnly EntryDate,
    [property: JsonPropertyName("mood")] int Mood,
    [property: JsonPropertyName("craving")] int Craving,
    [property: JsonPropertyName("usedToday")] bool UsedToday,
    [property: JsonPropertyName("triggers")] IReadOnlyList<string> Triggers,
    [property: JsonPropertyName("whatHelped")] IReadOnlyList<string> WhatHelped,
    [property: JsonPropertyName("note")] string? Note,

    // Whether PATCH will still be accepted for this entry. Sent so the screen
    // can show a past day as read-only rather than offering an edit the API
    // will refuse — see JournalEntry.IsEditableOn.
    [property: JsonPropertyName("isEditable")] bool IsEditable,

    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset UpdatedAt);

// A page of entries, newest first.
//
// nextCursor is the id to pass as ?cursor= for the following page, or null on
// the last one. A cursor rather than a page number because the diary grows at
// the newest end: with ?page=2, an entry written between two requests shifts
// every later page down by one and the reader sees the same entry twice.
public sealed record DiaryEntryPageResponse(
    [property: JsonPropertyName("entries")] IReadOnlyList<DiaryEntryResponse> Entries,
    [property: JsonPropertyName("nextCursor")] string? NextCursor);
