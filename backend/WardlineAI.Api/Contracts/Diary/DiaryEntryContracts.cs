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
    public int? Mood { get; set; }

    public int? Craving { get; set; }

    public bool? UsedToday { get; set; }

    public List<string?>? Triggers { get; set; }

    public List<string?>? WhatHelped { get; set; }

    public string? Note { get; set; }

    // The client's own id for this entry, carried so a retry cannot store the
    // same entry twice.
    //
    // A diary is written on a phone with bad signal: the request that timed out
    // may well have been stored, and without this the retry produces a second
    // row. With it the server recognises the retry and returns the entry it
    // already has. Optional, because a caller that does not send one simply
    // gets the old behaviour.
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
    public int? Mood { get; set; }

    public int? Craving { get; set; }

    public bool? UsedToday { get; set; }

    public List<string?>? Triggers { get; set; }

    public List<string?>? WhatHelped { get; set; }

    public string? Note { get; set; }
}

public sealed class DiaryEntryResponse : IEquatable<DiaryEntryResponse>
{
    public string EntryId { get; init; }
    public DateOnly EntryDate { get; init; }
    public int Mood { get; init; }
    public int Craving { get; init; }
    public bool UsedToday { get; init; }
    public IReadOnlyList<string> Triggers { get; init; }
    public IReadOnlyList<string> WhatHelped { get; init; }
    public string? Note { get; init; }

    // Whether PATCH will still be accepted for this entry. Sent so the screen
    // can show a past day as read-only rather than offering an edit the API
    // will refuse — see JournalEntry.IsEditableOn.
    public bool IsEditable { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }

    public DiaryEntryResponse(
        string entryId,
        DateOnly entryDate,
        int mood,
        int craving,
        bool usedToday,
        IReadOnlyList<string> triggers,
        IReadOnlyList<string> whatHelped,
        string? note,
        bool isEditable,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt)
    {
        EntryId = entryId;
        EntryDate = entryDate;
        Mood = mood;
        Craving = craving;
        UsedToday = usedToday;
        Triggers = triggers;
        WhatHelped = whatHelped;
        Note = note;
        IsEditable = isEditable;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
    }

    public bool Equals(DiaryEntryResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(EntryId, other.EntryId)
        && EqualityComparer<DateOnly>.Default.Equals(EntryDate, other.EntryDate)
        && EqualityComparer<int>.Default.Equals(Mood, other.Mood)
        && EqualityComparer<int>.Default.Equals(Craving, other.Craving)
        && EqualityComparer<bool>.Default.Equals(UsedToday, other.UsedToday)
        && EqualityComparer<IReadOnlyList<string>>.Default.Equals(Triggers, other.Triggers)
        && EqualityComparer<IReadOnlyList<string>>.Default.Equals(WhatHelped, other.WhatHelped)
        && EqualityComparer<string?>.Default.Equals(Note, other.Note)
        && EqualityComparer<bool>.Default.Equals(IsEditable, other.IsEditable)
        && EqualityComparer<DateTimeOffset>.Default.Equals(CreatedAt, other.CreatedAt)
        && EqualityComparer<DateTimeOffset>.Default.Equals(UpdatedAt, other.UpdatedAt);

    public override bool Equals(object? obj) => Equals(obj as DiaryEntryResponse);

    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(EntryId);
        hash.Add(EntryDate);
        hash.Add(Mood);
        hash.Add(Craving);
        hash.Add(UsedToday);
        hash.Add(Triggers);
        hash.Add(WhatHelped);
        hash.Add(Note);
        hash.Add(IsEditable);
        hash.Add(CreatedAt);
        hash.Add(UpdatedAt);
        return hash.ToHashCode();
    }

    public override string ToString() =>
        $"DiaryEntryResponse {{ EntryId = {EntryId}, EntryDate = {EntryDate}, Mood = {Mood}, Craving = {Craving}, "
        + $"UsedToday = {UsedToday}, Triggers = {Triggers}, WhatHelped = {WhatHelped}, Note = {Note}, "
        + $"IsEditable = {IsEditable}, CreatedAt = {CreatedAt}, UpdatedAt = {UpdatedAt} }}";

    public static bool operator ==(DiaryEntryResponse? left, DiaryEntryResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(DiaryEntryResponse? left, DiaryEntryResponse? right) => !(left == right);
}

// A page of entries, newest first.
//
// nextCursor is the id to pass as ?cursor= for the following page, or null on
// the last one. A cursor rather than a page number because the diary grows at
// the newest end: with ?page=2, an entry written between two requests shifts
// every later page down by one and the reader sees the same entry twice.
public sealed class DiaryEntryPageResponse : IEquatable<DiaryEntryPageResponse>
{
    public IReadOnlyList<DiaryEntryResponse> Entries { get; init; }
    public string? NextCursor { get; init; }

    public DiaryEntryPageResponse(IReadOnlyList<DiaryEntryResponse> entries, string? nextCursor)
    {
        Entries = entries;
        NextCursor = nextCursor;
    }

    public bool Equals(DiaryEntryPageResponse? other) =>
        other is not null
        && EqualityComparer<IReadOnlyList<DiaryEntryResponse>>.Default.Equals(Entries, other.Entries)
        && EqualityComparer<string?>.Default.Equals(NextCursor, other.NextCursor);

    public override bool Equals(object? obj) => Equals(obj as DiaryEntryPageResponse);

    public override int GetHashCode() => HashCode.Combine(Entries, NextCursor);

    public override string ToString() => $"DiaryEntryPageResponse {{ Entries = {Entries}, NextCursor = {NextCursor} }}";

    public static bool operator ==(DiaryEntryPageResponse? left, DiaryEntryPageResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(DiaryEntryPageResponse? left, DiaryEntryPageResponse? right) => !(left == right);
}
