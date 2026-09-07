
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
        builder.Services.AddSingleton<RiskAssessmentService>();
        builder.Services.AddSingleton<ActionPlanService>();
        builder.Services.AddSingleton<PreferencesService>();
        builder.Services.AddSingleton<DiaryService>();
        builder.Services.AddSingleton<DiaryInsightsService>();

        // Drafts live on disk in the app's private directory, behind the same
        // kind of seam ISessionStore puts over SecureStorage.
        builder.Services.AddSingleton<IDiaryDraftStore, FileDiaryDraftStore>();
        builder.Services.AddSingleton<DiaryDraftSync>();

        // The diary stamps its drafts, and the tests replace this to control
        // what "now" is.
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<StartupRouter>();

        builder.Services.AddSingleton<AppShell>();

        // The shell's own screens: one instance each, assigned as ShellContent.
        builder.Services.AddSingleton<StartupPage>();
        builder.Services.AddSingleton<ModeSelectionPage>();
        builder.Services.AddSingleton<ProblemDashboardPage>();
        builder.Services.AddSingleton<ParentDashboardPage>();
        builder.Services.AddSingleton<FriendDashboardPage>();

        // A tab screen like the dashboards, so it keeps its draft while the
        // user moves between tabs rather than rebuilding on every visit.
        builder.Services.AddSingleton<DiaryPage>();

        // Pushed screens, resolved by Shell when their route is navigated to.
        // Transient, not singleton: a pushed page can legitimately appear twice
        // in one stack, and a single instance cannot be in two places.
        foreach (var page in RouteRegistrar.DetailPages.Values)
        {
            builder.Services.AddTransient(page);
        }

        return builder.Build();
    }

    private static void ConfigureAddress(IServiceProvider services, HttpClient client) =>
        client.BaseAddress = services.GetRequiredService<ApiOptions>().BaseAddress;
}
