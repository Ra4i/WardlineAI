using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Diary;

// GET /diary-insights. Same arrangement as the other services: the request goes
// through WardlineApiClient, so the session token is attached by the pipeline
// and nothing here touches it.
//
// One call, and deliberately no way to ask for an analysis and wait for one. The
// API refreshes in the background and answers with what it has; a screen that
// could block on a fortnight of analysis is exactly what this feature is built
// to avoid.
public sealed class DiaryInsightsService(WardlineApiClient api)
{
    public async Task<DiaryInsights> GetAsync(CancellationToken cancellationToken = default) =>
        await api.Http.GetFromJsonAsync<DiaryInsights>("/diary-insights", cancellationToken)
            ?? throw new InvalidOperationException("The API returned no diary insights.");
}
