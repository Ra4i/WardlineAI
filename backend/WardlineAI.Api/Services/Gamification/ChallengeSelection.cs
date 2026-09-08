using WardlineAI.Api.Entities.Gamification;

namespace WardlineAI.Api.Services.Gamification;

// Picks the day's challenges. Pure and database-free by design — see
// ChallengeSelectionTests for why this is tested directly rather than only
// indirectly through a Postgres-backed sweep.
public static class ChallengeSelection
{
    // Up to `count` templates from `active`, excluding whatever ids are in
    // `excludeTemplateIds` — normally yesterday's assigned set, so a day
    // never simply repeats the one before it.
    public static IReadOnlyList<ChallengeTemplate> Select(
        IReadOnlyList<ChallengeTemplate> active,
        IReadOnlyCollection<Guid> excludeTemplateIds,
        Random random,
        int count)
    {
        if (active.Count == 0)
        {
            return [];
        }

        var pool = active.Where(template => !excludeTemplateIds.Contains(template.Id)).ToList();

        // Too few templates in the library to avoid every repeat: reusing
        // some is preferable to a short or empty set, since a fresh-but-
        // always-present card is the point, not a guarantee of zero repeats
        // when the library itself is smaller than a day's pick.
        if (pool.Count == 0)
        {
            pool = [.. active];
        }

        var take = Math.Min(count, pool.Count);

        return [.. pool.OrderBy(_ => random.Next()).Take(take)];
    }
}
