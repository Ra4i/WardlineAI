using System.Text.Json;
using System.Text.Json.Serialization;

namespace WardlineAI.Api.Entities;

public sealed record DiaryTags
{
    public const int MaxTags = 12;

    public const int MaxTagLength = 40;

    public static DiaryTags Empty { get; } = new();

    [JsonPropertyName("tags")]
    public IReadOnlyList<string> Tags { get; init; } = [];

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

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

    public bool HasOverlongTag() => Tags.Any(tag => tag.Length > MaxTagLength);

    public string ToJson() => JsonSerializer.Serialize(this, SerializerOptions);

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
