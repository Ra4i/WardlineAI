using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Diary;

public sealed class DiaryInsightsService(WardlineApiClient api)
{
    public async Task<DiaryInsights> GetAsync(CancellationToken cancellationToken = default) =>
        await api.Http.GetFromJsonAsync<DiaryInsights>("/diary-insights", cancellationToken)
            ?? throw new InvalidOperationException("The API returned no diary insights.");
}
