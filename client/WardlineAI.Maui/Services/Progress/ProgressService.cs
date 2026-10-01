using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Progress;

public sealed class ProgressService(WardlineApiClient api)
{
    public async Task<ProgressResponse> GetAsync(
        string range = ProgressRanges.Default, CancellationToken cancellationToken = default) =>
        await api.Http.GetFromJsonAsync<ProgressResponse>($"/progress?range={range}", cancellationToken)
            ?? throw new InvalidOperationException("The API returned no progress.");
}
