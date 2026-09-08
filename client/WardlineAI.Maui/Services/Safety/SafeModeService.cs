using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Safety;

// The calls the Safe Mode screen and its location timer make. Nothing here
// decides when Safe Mode should turn on or how often to send a location — see
// SafeModePage and SafeModeLocationTimer — this is only the wire.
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

    // The only call SafeModeLocationTimer makes. A 400 means Safe Mode has
    // turned off server side since the last tick — the timer treats that the
    // same as any other failed tick and simply stops sending on the next one.
    public async Task PostLocationAsync(
        double latitude, double longitude, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PostAsJsonAsync(
            "/safe-mode/location", new { latitude, longitude }, cancellationToken);

        response.EnsureSuccessStatusCode();
    }
}
