namespace WardlineAI.Maui.Services;

public sealed class WardlineApiClient(HttpClient httpClient)
{
    public HttpClient Http => httpClient;
}
