using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.RiskPrediction;

public sealed class RiskPredictionService(WardlineApiClient api)
{
    public async Task<RiskPredictions> GetAsync(CancellationToken cancellationToken = default) =>
        await api.Http.GetFromJsonAsync<RiskPredictions>("/risk-predictions", cancellationToken)
            ?? throw new InvalidOperationException("The API returned no risk predictions.");
}
