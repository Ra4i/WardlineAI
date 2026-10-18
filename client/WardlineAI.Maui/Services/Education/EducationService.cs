using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Education;

public sealed class EducationService(WardlineApiClient api)
{
    public async Task<IReadOnlyList<EducationItem>> GetAsync(
        string mode, CancellationToken cancellationToken = default) =>
        await api.Http.GetFromJsonAsync<List<EducationItem>>($"/education?mode={mode}", cancellationToken)
            ?? [];

    // Without a mode the backend uses the one on the caller's profile.
    public async Task<IReadOnlyList<EducationItem>> GetForOwnModeAsync(CancellationToken cancellationToken = default) =>
        await api.Http.GetFromJsonAsync<List<EducationItem>>("/education", cancellationToken)
            ?? [];
}
