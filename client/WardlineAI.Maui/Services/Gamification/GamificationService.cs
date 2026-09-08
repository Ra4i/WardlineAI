using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Gamification;

// GET /gamification/points and GET /gamification/badges. Nothing here awards
// anything — see the backend's GamificationService for that; this is purely
// the read side the dashboard shows.
public sealed class GamificationService(WardlineApiClient api)
{
    public async Task<UserPoints> GetPointsAsync(CancellationToken cancellationToken = default) =>
        await api.Http.GetFromJsonAsync<UserPoints>("/gamification/points", cancellationToken)
        ?? throw new InvalidOperationException("The API returned no points.");

    // Newest first — see the API's own ordering — so callers wanting "the
    // most recent badge" can take the first element.
    public async Task<IReadOnlyList<BadgeAward>> GetBadgesAsync(CancellationToken cancellationToken = default) =>
        await api.Http.GetFromJsonAsync<List<BadgeAward>>("/gamification/badges", cancellationToken) ?? [];
}
