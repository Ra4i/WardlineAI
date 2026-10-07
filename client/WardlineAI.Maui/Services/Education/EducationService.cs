using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Education;

public sealed class EducationService(WardlineApiClient api)
{
    public async Task<IReadOnlyList<EducationItem>> GetAsync(
        string mode, CancellationToken cancellationToken = default) =>
        await api.Http.GetFromJsonAsync<List<EducationItem>>($"/education?mode={mode}", cancellationToken)
            ?? [];
}
