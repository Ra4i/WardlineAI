using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Profile;

// What GET /profile says, in the app's own terms.
public sealed record ProfileInfo(AppMode? Mode, bool PeerChatEnabled, int PeerChatRetentionDays);

public sealed class ProfileService(WardlineApiClient api)
{
    public async Task<ProfileInfo> GetAsync(CancellationToken cancellationToken = default)
    {
        var profile = await api.Http.GetFromJsonAsync<ProfileResponse>("/profile", cancellationToken)
            ?? throw new InvalidOperationException("The API returned an empty profile.");

        return new ProfileInfo(
            AppModes.TryParse(profile.Mode, out var mode) ? mode : null,
            profile.PeerChatEnabled,
            profile.PeerChatRetentionDays);
    }

    public async Task<AppMode?> GetModeAsync(CancellationToken cancellationToken = default) =>
        (await GetAsync(cancellationToken)).Mode;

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
