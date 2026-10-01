using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Safety;

public sealed class SafeModeService(WardlineApiClient api)
{
    public async Task<SafeModeStatus> GetStatusAsync(CancellationToken cancellationToken = default) =>
        await api.Http.GetFromJsonAsync<SafeModeStatus>("/safe-mode", cancellationToken)
        ?? throw new InvalidOperationException("The API returned no Safe Mode status.");

    public async Task<SafeModeStatus> ActivateAsync(
        IReadOnlyList<string> trustedContactIds,
        int? inactivityThresholdMinutes,
        CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PostAsJsonAsync(
            "/safe-mode/activate",
            new { trustedContactIds, inactivityThresholdMinutes },
            cancellationToken);

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<SafeModeStatus>(cancellationToken)
            ?? throw new InvalidOperationException("The API returned no Safe Mode status.");
    }

    public async Task<SafeModeStatus> DeactivateAsync(CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PostAsync("/safe-mode/deactivate", content: null, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<SafeModeStatus>(cancellationToken)
            ?? throw new InvalidOperationException("The API returned no Safe Mode status.");
    }

    public async Task<SafeModeStatus> UpdateSettingsAsync(
        IReadOnlyList<string>? trustedContactIds,
        int? inactivityThresholdMinutes,
        CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PatchAsJsonAsync(
            "/safe-mode/settings",
            new { trustedContactIds, inactivityThresholdMinutes },
            cancellationToken);

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<SafeModeStatus>(cancellationToken)
            ?? throw new InvalidOperationException("The API returned no Safe Mode status.");
    }

    public async Task PostLocationAsync(
        double latitude, double longitude, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PostAsJsonAsync(
            "/safe-mode/location", new { latitude, longitude }, cancellationToken);

        response.EnsureSuccessStatusCode();
    }
}
