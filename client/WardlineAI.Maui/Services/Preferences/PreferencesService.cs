using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Preferences;

public sealed class PreferencesService(WardlineApiClient api)
{
    public async Task<UserPreferences> GetAsync(CancellationToken cancellationToken = default) =>
        await api.Http.GetFromJsonAsync<UserPreferences>("/preferences", cancellationToken)
        ?? throw new InvalidOperationException("The API returned no preferences.");

    public async Task<UserPreferences> UpdateAsync(
        PreferencesUpdate update, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PatchAsJsonAsync("/preferences", update, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<UserPreferences>(cancellationToken)
            ?? throw new InvalidOperationException("The API returned no preferences.");
    }
}
