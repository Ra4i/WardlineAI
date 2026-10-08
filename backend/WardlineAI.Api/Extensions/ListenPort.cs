namespace WardlineAI.Api.Extensions;

public static class ListenPort
{
    // Render (and similar hosts) tell a service which port to bind through PORT.
    // Null when PORT is unset or not a valid port, so the configured address
    // (ASPNETCORE_HTTP_PORTS / ASPNETCORE_URLS) stays in force.
    public static string? UrlFor(string? port) =>
        int.TryParse(port, out var number) && number is >= 1 and <= 65535
            ? $"http://0.0.0.0:{number}"
            : null;
}
