using WardlineAI.Maui.Pages.Chat;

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
        builder.Services.AddSingleton<ProgressService>();
        builder.Services.AddSingleton<RiskPredictionService>();
        builder.Services.AddSingleton<TrustedContactsService>();
        builder.Services.AddSingleton<SafeModeService>();
        builder.Services.AddSingleton<IConsentStore, DevicePreferencesConsentStore>();
        builder.Services.AddSingleton<IDisclaimerConsentStore, DevicePreferencesDisclaimerConsentStore>();
        builder.Services.AddSingleton<IGeolocationProvider, DeviceGeolocationProvider>();
        builder.Services.AddSingleton<CrisisResourcesService>();
        builder.Services.AddSingleton<SosEventsService>();
        builder.Services.AddSingleton<GamificationService>();
        builder.Services.AddSingleton<ISeenBadgesStore, DevicePreferencesSeenBadgesStore>();
        builder.Services.AddSingleton<EducationService>();

        // One selection for the app's lifetime, not one per navigation: it
        // only ever holds the single item most recently tapped, which is
        // exactly the lifetime a singleton gives it — see EducationSelection.
        builder.Services.AddSingleton<EducationSelection>();

        // One timer for the app's lifetime, not one per page visit — Safe
        // Mode keeps sending while the user is elsewhere in the app, the same
        // reasoning ChatService's single hub connection follows.
        builder.Services.AddSingleton<SafeModeLocationTimer>();

        // Singleton: one hub connection for the app's lifetime, not one per
        // message — see ChatService.
        builder.Services.AddSingleton<ChatService>();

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
        builder.Services.AddSingleton<DisclaimerPage>();
        builder.Services.AddSingleton<ModeSelectionPage>();
        builder.Services.AddSingleton<ProblemDashboardPage>();
        builder.Services.AddSingleton<ParentDashboardPage>();
        builder.Services.AddSingleton<FriendDashboardPage>();

        // A tab screen like the dashboards, so it keeps its draft while the
        // user moves between tabs rather than rebuilding on every visit.
        builder.Services.AddSingleton<DiaryPage>();

        // Same reasoning: the range someone picked stays picked when they
        // switch tabs and come back, rather than resetting to the default.
        builder.Services.AddSingleton<ProgressPage>();

        // Same reasoning again: the conversation on screen is the one
        // ChatService already has a connection open for. Two pages, not
        // one, because each mode's tab needs its own instance — a MAUI view
        // cannot be the Content of two ShellContent elements at once — but
        // both share the one ChatService above.
        builder.Services.AddSingleton<ProblemChatPage>();
        builder.Services.AddSingleton<ParentChatPage>();

        // One instance per mode, the same reasoning as the chat pages above:
        // a MAUI view cannot be the Content of two ShellContent elements at
        // once, even though all three read from the same EducationService.
        builder.Services.AddSingleton<ProblemEducationPage>();
        builder.Services.AddSingleton<ParentEducationPage>();
        builder.Services.AddSingleton<FriendEducationPage>();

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
