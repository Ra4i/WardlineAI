using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Profile;

public sealed class ProfileService(WardlineApiClient api)
{
    public async Task<AppMode?> GetModeAsync(CancellationToken cancellationToken = default)
    {
        var profile = await api.Http.GetFromJsonAsync<ProfileResponse>("/profile", cancellationToken)
            ?? throw new InvalidOperationException("The API returned an empty profile.");

        return AppModes.TryParse(profile.Mode, out var mode) ? mode : null;
    }

    public async Task<string> SetModeAsync(AppMode mode, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PatchAsJsonAsync(
            "/profile/mode", new { mode = AppModes.ToWire(mode) }, cancellationToken);

        response.EnsureSuccessStatusCode();

        var profile = await response.Content.ReadFromJsonAsync<ProfileResponse>(cancellationToken);

        if (!AppModes.TryParse(profile?.Mode, out var stored))
        {
            throw new InvalidOperationException("The API did not return the updated mode.");
        }

        return AppRoutes.AbsoluteFor(stored);
    }

    public async Task DeleteAccountAsync(CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.DeleteAsync("/profile", cancellationToken);

        response.EnsureSuccessStatusCode();
    }
}
