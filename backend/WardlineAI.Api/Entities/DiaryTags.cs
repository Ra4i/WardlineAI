using System.Text.Json;
using System.Text.Json.Serialization;

namespace WardlineAI.Api.Entities;

// What set off a craving, and what helped. Stored as a jsonb array of short
// strings rather than as free prose.
//
// Tags, because TASK-015 is asked to find patterns across weeks of entries, and
// "усилно на работа" written eleven different ways is eleven facts rather than
// one. The client offers a preset list and lets people add their own, so the
// vocabulary is theirs — but a repeated tag is repeated exactly.
//
// The free-text half of "text/tags" is DiaryEntry.Note, which is where anything
// that does not fit a tag belongs. Nothing analyses the note.
public sealed record DiaryTags
{
    // Enough for "who I was with, where I was, what happened, how tired I was"
    // and not enough to become a diary entry in its own right.
    public const int MaxTags = 12;

    // Long enough for a short phrase, short enough that prose does not fit.
    public const int MaxTagLength = 40;

    public static DiaryTags Empty { get; } = new();

    [JsonPropertyName("tags")]
    public IReadOnlyList<string> Tags { get; init; } = [];

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    // Trims, drops blanks, removes duplicates, and keeps the first MaxTags.
    //
    // Cleaning rather than rejecting: a trailing space or a tag entered twice is
    // a slip of the thumb, and refusing the whole entry over one would cost
    // someone the thing they had just written. Anything that survives is stored
    // exactly as typed, because the words are the user's.
    //
    // Case is preserved but ignored when deduplicating, so "Стрес" and "стрес"
    // do not both survive — they are the same fact about the day.
    public static DiaryTags From(IEnumerable<string?>? tags)
    {
        if (tags is null)
        {
            return Empty;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var kept = new List<string>();

        foreach (var tag in tags)
        {
            var trimmed = tag?.Trim();

            if (string.IsNullOrEmpty(trimmed) || !seen.Add(trimmed))
            {
                continue;
            }

            kept.Add(trimmed);

            if (kept.Count == MaxTags)
            {
                break;
            }
        }

        return new DiaryTags { Tags = kept };
    }

    // Whether any tag is too long to be a tag. Checked separately from From so
    // the caller can refuse the request rather than silently truncating
    // someone's words — the one thing cleaning must never do.
    public bool HasOverlongTag() => Tags.Any(tag => tag.Length > MaxTagLength);

    public string ToJson() => JsonSerializer.Serialize(this, SerializerOptions);

    // An unreadable value falls back to empty rather than failing the request.
    // A diary entry whose tags cannot be parsed is still a mood, a craving and a
    // day, which is most of what the entry was for — see UserPreferences for the
    // same trade. The next write repairs the row.
    public static DiaryTags FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Empty;
        }

        try
        {
            return JsonSerializer.Deserialize<DiaryTags>(json, SerializerOptions) ?? Empty;
        }
        catch (JsonException)
        {
            return Empty;
        }
    }

    // Value equality over the list, not the reference — this is what lets EF's
    // ValueComparer notice a change. Records give it to us for the record
    // itself, but IReadOnlyList compares by reference, so it is spelled out.
    public bool Equals(DiaryTags? other) =>
        other is not null && Tags.SequenceEqual(other.Tags, StringComparer.Ordinal);

    public override int GetHashCode()
    {
        var hash = new HashCode();

        foreach (var tag in Tags)
        {
            hash.Add(tag, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }
}
