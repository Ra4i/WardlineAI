using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Progress;

// The one call this feature makes. Same arrangement as the other feature
// services: requests go through WardlineApiClient, so the session token is
// attached by the pipeline and nothing here touches it.
public sealed class ProgressService(WardlineApiClient api)
{
    public async Task<ProgressResponse> GetAsync(
        string range = ProgressRanges.Default, CancellationToken cancellationToken = default) =>
        await api.Http.GetFromJsonAsync<ProgressResponse>($"/progress?range={range}", cancellationToken)
            ?? throw new InvalidOperationException("The API returned no progress.");
}
