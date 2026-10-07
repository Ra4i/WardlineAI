using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Session;

public sealed class SessionClient(HttpClient httpClient)
{
    public async Task<SessionResponse> CreateAsync(CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsync("/session", content: null, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await ReadAsync(response, cancellationToken);
    }

    public async Task<SessionResponse?> RefreshAsync(string token, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/session");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await httpClient.SendAsync(request, cancellationToken);

        if (response.StatusCode is HttpStatusCode.Unauthorized)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        return await ReadAsync(response, cancellationToken);
    }

    private static async Task<SessionResponse> ReadAsync(
        HttpResponseMessage response, CancellationToken cancellationToken) =>
        await response.Content.ReadFromJsonAsync<SessionResponse>(cancellationToken)
        ?? throw new InvalidOperationException("The API returned an empty session response.");
}
