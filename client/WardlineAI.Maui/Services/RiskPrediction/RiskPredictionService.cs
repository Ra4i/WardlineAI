using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.RiskPrediction;

// GET /risk-predictions. Same arrangement as DiaryInsightsService: the
// request goes through WardlineApiClient, so the session token is attached by
// the pipeline and nothing here touches it.
//
// One call, and deliberately no way to ask for a forecast and wait for one —
// TASK-021 only ever produces one from its nightly sweep, never inline with
// this call.
public sealed class RiskPredictionService(WardlineApiClient api)
{
    public async Task<RiskPredictions> GetAsync(CancellationToken cancellationToken = default) =>
        await api.Http.GetFromJsonAsync<RiskPredictions>("/risk-predictions", cancellationToken)
            ?? throw new InvalidOperationException("The API returned no risk predictions.");
}
