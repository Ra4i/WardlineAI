using WardlineAI.Maui.Pages;
using WardlineAI.Maui.Services;

namespace WardlineAI.Maui;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        builder.Services.AddSingleton<ApiOptions>();
        builder.Services.AddSingleton<ISessionStore, SecureSessionStore>();
        builder.Services.AddSingleton<SessionService>();
        builder.Services.AddTransient<SessionAuthenticationHandler>();

        // No authentication handler: this client is how a token is obtained in
        // the first place, so adding one would be a cycle.
        builder.Services.AddHttpClient<SessionClient>(ConfigureAddress);

        // Everything else goes through here and is authenticated automatically.
        builder.Services.AddHttpClient<WardlineApiClient>(ConfigureAddress)
            .AddHttpMessageHandler<SessionAuthenticationHandler>();

        builder.Services.AddSingleton<ProfileService>();
        builder.Services.AddSingleton<PreferencesService>();
        builder.Services.AddSingleton<StartupRouter>();

        builder.Services.AddSingleton<AppShell>();
        builder.Services.AddSingleton<StartupPage>();
        builder.Services.AddSingleton<ModeSelectionPage>();
        builder.Services.AddSingleton<ProblemDashboardPage>();
        builder.Services.AddSingleton<ParentDashboardPage>();
        builder.Services.AddSingleton<FriendDashboardPage>();
        builder.Services.AddSingleton<SettingsPage>();

        return builder.Build();
    }

    private static void ConfigureAddress(IServiceProvider services, HttpClient client) =>
        client.BaseAddress = services.GetRequiredService<ApiOptions>().BaseAddress;
}
