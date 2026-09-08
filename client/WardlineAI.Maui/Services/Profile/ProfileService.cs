using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Profile;

// The reusable mode-change call. Mode selection uses it on first launch and
// Settings uses the same method to change mode later — there is no second code
// path for "changing" versus "choosing".
public sealed class ProfileService(WardlineApiClient api)
{
    public async Task<AppMode?> GetModeAsync(CancellationToken cancellationToken = default)
    {
        var profile = await api.Http.GetFromJsonAsync<ProfileResponse>("/profile", cancellationToken)
            ?? throw new InvalidOperationException("The API returned an empty profile.");

        return AppModes.TryParse(profile.Mode, out var mode) ? mode : null;
    }

    // Returns the route to navigate to, so callers do not each have to remember
    // to consult AppRoutes.
    public async Task<string> SetModeAsync(AppMode mode, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PatchAsJsonAsync(
            "/profile/mode", new { mode = AppModes.ToWire(mode) }, cancellationToken);

        response.EnsureSuccessStatusCode();

        var profile = await response.Content.ReadFromJsonAsync<ProfileResponse>(cancellationToken);

        // Trust what came back rather than what was sent: if the API ever
        // normalises or rejects-and-keeps a mode, navigation follows the truth.
        if (!AppModes.TryParse(profile?.Mode, out var stored))
        {
            throw new InvalidOperationException("The API did not return the updated mode.");
        }

        return AppRoutes.AbsoluteFor(stored);
    }

    // Soft-deletes the account server-side — see ProfileController.Delete
    // and docs/privacy-audit.md for what "deleted" means. Does not touch
    // the local session itself: the caller's own token is rejected by the
    // API from this point on, and SessionService already replaces a
    // rejected token with a fresh one the next time anything asks it for
    // one, the same self-healing path a signing-key rotation goes through.
    public async Task DeleteAccountAsync(CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.DeleteAsync("/profile", cancellationToken);

        response.EnsureSuccessStatusCode();
    }
}
