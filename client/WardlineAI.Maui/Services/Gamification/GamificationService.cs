using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Gamification;

public sealed class GamificationService(WardlineApiClient api)
{
    public async Task<UserPoints> GetPointsAsync(CancellationToken cancellationToken = default) =>
        await api.Http.GetFromJsonAsync<UserPoints>("/gamification/points", cancellationToken)
        ?? throw new InvalidOperationException("The API returned no points.");

    public async Task<IReadOnlyList<BadgeAward>> GetBadgesAsync(CancellationToken cancellationToken = default) =>
        await api.Http.GetFromJsonAsync<List<BadgeAward>>("/gamification/badges", cancellationToken) ?? [];
}
