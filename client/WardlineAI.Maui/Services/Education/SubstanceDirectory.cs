namespace WardlineAI.Maui.Services.Education;

// The A–Z entries the Education list last loaded, so the detail page can open
// by slug at once. A slug it does not hold yet (the detail page restored on
// its own) is looked up with one fresh request.
public sealed class SubstanceDirectory(EducationService education)
{
    private IReadOnlyList<SubstanceEntry> _entries = [];

    public void Remember(IReadOnlyList<SubstanceEntry> entries) => _entries = entries;

    public SubstanceEntry? Find(string? slug) =>
        string.IsNullOrEmpty(slug) ? null : _entries.FirstOrDefault(entry => entry.Slug == slug);

    // Null when the slug is unknown; throws when the request fails.
    public async Task<SubstanceEntry?> FindAsync(string? slug, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(slug))
        {
            return null;
        }

        if (Find(slug) is { } known)
        {
            return known;
        }

        Remember(SubstanceCatalog.From(await education.GetForOwnModeAsync(cancellationToken)));

        return Find(slug);
    }
}
