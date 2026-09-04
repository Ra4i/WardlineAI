using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Preferences;

// Reads and writes preferences. Nothing here acts on them — sending a
// notification or defaulting to safe mode belongs to the features that own
// those behaviours.
public sealed class PreferencesService(WardlineApiClient api)
{
    public async Task<UserPreferences> GetAsync(CancellationToken cancellationToken = default) =>
        await api.Http.GetFromJsonAsync<UserPreferences>("/preferences", cancellationToken)
        ?? throw new InvalidOperationException("The API returned no preferences.");

    // Returns the complete set as the API now holds it, not just the changed
    // keys, so the caller can rebind every control from one answer.
    public async Task<UserPreferences> UpdateAsync(
        PreferencesUpdate update, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PatchAsJsonAsync("/preferences", update, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<UserPreferences>(cancellationToken)
            ?? throw new InvalidOperationException("The API returned no preferences.");
    }
}
