using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Services.Education;

public sealed record SubstanceSeedResult(int Added, int Updated, int Removed);

// Copies the drug A–Z into educational_content right after the migrations run
// (MigrationExtensions). Rows are matched by slug, so a second run changes
// nothing; an entry taken out of the file is taken out of the table. Only
// substance rows are written or removed; every mode sees them.
public sealed class SubstanceContentSeeder(WardlineDbContext database, TimeProvider clock)
{
    public Task<SubstanceSeedResult> SeedAsync(CancellationToken cancellationToken = default) =>
        SeedAsync(SubstanceCatalog.Load(), cancellationToken);

    public async Task<SubstanceSeedResult> SeedAsync(
        IReadOnlyList<SubstanceEntry> entries, CancellationToken cancellationToken = default)
    {
        var slugs = entries.Select(entry => entry.Slug).ToArray();

        var rows = await database.EducationalContent
            .Where(row => row.ContentType == EducationalContentType.Substance
                || (row.Slug != null && slugs.Contains(row.Slug)))
            .ToListAsync(cancellationToken);

        // The slug index is unique across all content; never take over another kind of item.
        if (rows.FirstOrDefault(row => row.ContentType != EducationalContentType.Substance) is { } clash)
        {
            throw new InvalidOperationException(
                $"The drug A–Z slug '{clash.Slug}' is already used by other educational content.");
        }

        var bySlug = rows
            .Where(row => row.Slug is not null)
            .ToDictionary(row => row.Slug!, StringComparer.Ordinal);
        var now = clock.GetUtcNow();
        int added = 0, updated = 0;

        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            var body = SubstanceCatalog.ToJson(entry);
            var order = index + 1;

            if (!bySlug.TryGetValue(entry.Slug, out var row))
            {
                database.EducationalContent.Add(new EducationalContent
                {
                    Title = entry.Title,
                    Slug = entry.Slug,
                    ContentType = EducationalContentType.Substance,
                    Body = body,
                    TargetModes = [],
                    Category = SubstanceCatalog.Category,
                    DisplayOrder = order,
                    IsPublished = true,
                    CreatedAt = now,
                    UpdatedAt = now,
                });

                added++;
                continue;
            }

            if (IsCurrent(row, entry, body, order))
            {
                continue;
            }

            row.Title = entry.Title;
            row.Body = body;
            row.TargetModes = [];
            row.Category = SubstanceCatalog.Category;
            row.DisplayOrder = order;
            row.IsPublished = true;
            row.UpdatedAt = now;

            updated++;
        }

        var stale = rows
            .Where(row => row.Slug is null || !slugs.Contains(row.Slug, StringComparer.Ordinal))
            .ToList();
        database.EducationalContent.RemoveRange(stale);

        await database.SaveChangesAsync(cancellationToken);

        return new SubstanceSeedResult(added, updated, stale.Count);
    }

    // jsonb stores the body in its own key order and spacing, so compare values, not text.
    private static bool IsCurrent(EducationalContent row, SubstanceEntry entry, string body, int order) =>
        row.Title == entry.Title
        && row.Category == SubstanceCatalog.Category
        && row.DisplayOrder == order
        && row.IsPublished
        && row.TargetModes.Count == 0
        && JsonNode.DeepEquals(JsonNode.Parse(row.Body), JsonNode.Parse(body));
}
