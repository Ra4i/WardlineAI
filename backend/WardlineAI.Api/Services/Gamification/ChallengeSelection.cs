namespace WardlineAI.Api.Services.Gamification;

public static class ChallengeSelection
{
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

        if (pool.Count == 0)
        {
            pool = [.. active];
        }

        var take = Math.Min(count, pool.Count);

        return [.. pool.OrderBy(_ => random.Next()).Take(take)];
    }
}
