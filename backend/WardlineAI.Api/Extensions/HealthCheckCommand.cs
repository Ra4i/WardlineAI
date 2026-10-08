namespace WardlineAI.Api.Extensions;

// `dotnet WardlineAI.Api.dll --healthcheck <url>` asks a running instance for
// its /health and exits 0 if it answered 2xx, 1 otherwise. It exists for the
// container health check in docker-compose.yml: the runtime image is not
// guaranteed to carry curl or wget, but it always carries dotnet.
public static class HealthCheckCommand
{
    private const string Flag = "--healthcheck";

    // Null when the arguments are not a health check, so the app starts normally.
    public static async Task<int?> RunIfRequestedAsync(string[] args)
    {
        if (args is not [Flag, var url])
        {
            return null;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var address))
        {
            return 1;
        }

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
            using var response = await client.GetAsync(address);

            return response.IsSuccessStatusCode ? 0 : 1;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return 1;
        }
    }
}
