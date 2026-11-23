using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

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

        await EnsureSuccessAsync(response, cancellationToken);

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

        await EnsureSuccessAsync(response, cancellationToken);

        return await response.Content.ReadFromJsonAsync<SafeModeStatus>(cancellationToken)
            ?? throw new InvalidOperationException("The API returned no Safe Mode status.");
    }

    // The status has been shown; the server stops sending the notice.
    public async Task DismissNoticeAsync(CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PostAsync("/safe-mode/notice/dismiss", content: null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    // The one refusal the person can act on gets its own exception, recognised by
    // the server error code (never by its English message), so the screen can
    // answer in Bulgarian. Anything else stays an ordinary HTTP failure.
    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode == HttpStatusCode.BadRequest
            && await ReadErrorCodeAsync(response, cancellationToken) == NeedsContactCode)
        {
            throw new SafeModeNeedsContactException();
        }

        response.EnsureSuccessStatusCode();
    }

    private const string NeedsContactCode = "safe_mode_needs_contact";

    private static async Task<string?> ReadErrorCodeAsync(
        HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            using var body = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);

            return body.RootElement.TryGetProperty("error", out var error)
                && error.TryGetProperty("code", out var code)
                    ? code.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public async Task PostLocationAsync(
        double latitude, double longitude, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PostAsJsonAsync(
            "/safe-mode/location", new { latitude, longitude }, cancellationToken);

        response.EnsureSuccessStatusCode();
    }
}
