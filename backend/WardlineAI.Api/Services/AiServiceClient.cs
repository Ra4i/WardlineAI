namespace WardlineAI.Api.Services;

// Typed client for the Python AI service. Registered through
// IHttpClientFactory — never construct an HttpClient directly.
public sealed class AiServiceClient(HttpClient httpClient)
{
    public async Task<bool> IsHealthyAsync(CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.GetAsync("/health", cancellationToken);
        return response.IsSuccessStatusCode;
    }
}
