using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Safety;

// CRUD over /trusted-contacts, through the authenticated pipeline like every
// other feature service. Contact info is sent as plain JSON over HTTPS —
// encryption happens server side, on the way to the bytea columns — so this
// class has nothing of its own to protect beyond not logging what it sends.
public sealed class TrustedContactsService(WardlineApiClient api)
{
    public async Task<IReadOnlyList<TrustedContact>> ListAsync(CancellationToken cancellationToken = default) =>
        await api.Http.GetFromJsonAsync<List<TrustedContact>>("/trusted-contacts", cancellationToken) ?? [];

    public async Task<TrustedContact> CreateAsync(
        TrustedContactInput input, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PostAsJsonAsync("/trusted-contacts", input, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<TrustedContact>(cancellationToken)
            ?? throw new InvalidOperationException("The API returned no contact.");
    }

    public async Task<TrustedContact> UpdateAsync(
        string id, TrustedContactInput input, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PatchAsJsonAsync(
            $"/trusted-contacts/{id}", input, cancellationToken);

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<TrustedContact>(cancellationToken)
            ?? throw new InvalidOperationException("The API returned no contact.");
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.DeleteAsync($"/trusted-contacts/{id}", cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
