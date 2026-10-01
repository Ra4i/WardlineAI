using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.Diary;

public sealed class DiaryEntry : IEquatable<DiaryEntry>
{
    public string EntryId { get; init; }
    public DateOnly EntryDate { get; init; }
    public int Mood { get; init; }
    public int Craving { get; init; }
    public bool UsedToday { get; init; }
    public IReadOnlyList<string> Triggers { get; init; }
    public IReadOnlyList<string> WhatHelped { get; init; }
    public string? Note { get; init; }

    public bool IsEditable { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }

    public DiaryEntry(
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

    public bool Equals(DiaryEntry? other) =>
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

    public override bool Equals(object? obj) => Equals(obj as DiaryEntry);

    public override int GetHashCode()
    {
        var hash = new HashCode();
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
        $"DiaryEntry {{ EntryId = {EntryId}, EntryDate = {EntryDate}, Mood = {Mood}, Craving = {Craving}, UsedToday = {UsedToday}, Triggers = {Triggers}, WhatHelped = {WhatHelped}, Note = {Note}, IsEditable = {IsEditable}, CreatedAt = {CreatedAt}, UpdatedAt = {UpdatedAt} }}";

    public static bool operator ==(DiaryEntry? left, DiaryEntry? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(DiaryEntry? left, DiaryEntry? right) => !(left == right);
}

public sealed class DiaryEntryPage : IEquatable<DiaryEntryPage>
{
    public IReadOnlyList<DiaryEntry> Entries { get; init; }
    public string? NextCursor { get; init; }

    public DiaryEntryPage(IReadOnlyList<DiaryEntry> entries, string? nextCursor)
    {
        Entries = entries;
        NextCursor = nextCursor;
    }

    public bool Equals(DiaryEntryPage? other) =>
        other is not null
        && EqualityComparer<IReadOnlyList<DiaryEntry>>.Default.Equals(Entries, other.Entries)
        && EqualityComparer<string?>.Default.Equals(NextCursor, other.NextCursor);

    public override bool Equals(object? obj) => Equals(obj as DiaryEntryPage);

    public override int GetHashCode() => HashCode.Combine(Entries, NextCursor);

    public override string ToString() => $"DiaryEntryPage {{ Entries = {Entries}, NextCursor = {NextCursor} }}";

    public static bool operator ==(DiaryEntryPage? left, DiaryEntryPage? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(DiaryEntryPage? left, DiaryEntryPage? right) => !(left == right);
}

public sealed class CreateDiaryEntry : IEquatable<CreateDiaryEntry>
{
    public int Mood { get; init; }
    public int Craving { get; init; }
    public bool UsedToday { get; init; }
    public IReadOnlyList<string> Triggers { get; init; }
    public IReadOnlyList<string> WhatHelped { get; init; }
    public string? Note { get; init; }

    public string ClientEntryId { get; init; }

    public CreateDiaryEntry(
        int mood,
        int craving,
        bool usedToday,
        IReadOnlyList<string> triggers,
        IReadOnlyList<string> whatHelped,
        string? note,
        string clientEntryId)
    {
        Mood = mood;
        Craving = craving;
        UsedToday = usedToday;
        Triggers = triggers;
        WhatHelped = whatHelped;
        Note = note;
        ClientEntryId = clientEntryId;
    }

    public bool Equals(CreateDiaryEntry? other) =>
        other is not null
        && EqualityComparer<int>.Default.Equals(Mood, other.Mood)
        && EqualityComparer<int>.Default.Equals(Craving, other.Craving)
        && EqualityComparer<bool>.Default.Equals(UsedToday, other.UsedToday)
        && EqualityComparer<IReadOnlyList<string>>.Default.Equals(Triggers, other.Triggers)
        && EqualityComparer<IReadOnlyList<string>>.Default.Equals(WhatHelped, other.WhatHelped)
        && EqualityComparer<string?>.Default.Equals(Note, other.Note)
        && EqualityComparer<string>.Default.Equals(ClientEntryId, other.ClientEntryId);

    public override bool Equals(object? obj) => Equals(obj as CreateDiaryEntry);

    public override int GetHashCode() => HashCode.Combine(Mood, Craving, UsedToday, Triggers, WhatHelped, Note, ClientEntryId);

    public override string ToString() =>
        $"CreateDiaryEntry {{ Mood = {Mood}, Craving = {Craving}, UsedToday = {UsedToday}, Triggers = {Triggers}, WhatHelped = {WhatHelped}, Note = {Note}, ClientEntryId = {ClientEntryId} }}";

    public static bool operator ==(CreateDiaryEntry? left, CreateDiaryEntry? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(CreateDiaryEntry? left, CreateDiaryEntry? right) => !(left == right);
}

public sealed class UpdateDiaryEntry
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Mood { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Craving { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? UsedToday { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Triggers { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? WhatHelped { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Note { get; set; }
}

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
