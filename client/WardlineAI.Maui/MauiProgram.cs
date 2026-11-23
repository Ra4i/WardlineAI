using WardlineAI.Maui.Controls;
using WardlineAI.Maui.Pages.Chat;

namespace WardlineAI.Maui;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

#if ANDROID
        Microsoft.Maui.Handlers.EditorHandler.Mapper.AppendToMapping(nameof(BorderlessEditor), (handler, view) =>
        {
            if (view is BorderlessEditor)
            {
                handler.PlatformView.Background = null;
            }
        });

        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping(nameof(BorderlessEntry), (handler, view) =>
        {
            if (view is BorderlessEntry)
            {
                handler.PlatformView.Background = null;
            }
        });

        Microsoft.Maui.Handlers.PickerHandler.Mapper.AppendToMapping(nameof(BorderlessPicker), (handler, view) =>
        {
            if (view is BorderlessPicker)
            {
                handler.PlatformView.Background = null;
            }
        });
#endif

        builder.Services.AddSingleton<ApiOptions>();
        builder.Services.AddSingleton<ISessionStore, SecureSessionStore>();
        builder.Services.AddSingleton<SessionService>();
        builder.Services.AddTransient<SessionAuthenticationHandler>();

        builder.Services.AddHttpClient<SessionClient>(ConfigureAddress);

        builder.Services.AddHttpClient<WardlineApiClient>(ConfigureAddress)
            .AddHttpMessageHandler<SessionAuthenticationHandler>();

        // No session handler: logging in is the one request that must not
        // depend on already holding a token (see AccountClient).
        builder.Services.AddHttpClient<AccountClient>(ConfigureAddress);

        builder.Services.AddSingleton<AccountService>();
        builder.Services.AddSingleton<AccountPanel>();
        builder.Services.AddSingleton<WelcomeFlow>();
        builder.Services.AddSingleton<LoginFlow>();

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

        builder.Services.AddSingleton<EducationSelection>();
        builder.Services.AddSingleton<SubstanceDirectory>();

        builder.Services.AddSingleton<SafeModeLocationTimer>();
        builder.Services.AddSingleton(provider => new SafeModeLifecycle(
            provider.GetRequiredService<SafeModeService>(),
            provider.GetRequiredService<SafeModeLocationTimer>(),
            SafeModeIndicator.Instance));

        builder.Services.AddSingleton<IChatConnectionFactory, SignalRChatConnectionFactory>();
        builder.Services.AddSingleton<ChatService>();

        builder.Services.AddSingleton<IDiaryDraftStore, FileDiaryDraftStore>();
        builder.Services.AddSingleton<DiaryDraftSync>();

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<StartupRouter>();

        builder.Services.AddSingleton<AppShell>();

        builder.Services.AddSingleton<StartupPage>();
        builder.Services.AddSingleton<DisclaimerPage>();
        builder.Services.AddSingleton<WelcomePage>();
        builder.Services.AddSingleton<ModeSelectionPage>();
        builder.Services.AddSingleton<ProblemDashboardPage>();
        builder.Services.AddSingleton<ParentDashboardPage>();
        builder.Services.AddSingleton<FriendDashboardPage>();

        builder.Services.AddSingleton<DiaryPage>();

        builder.Services.AddSingleton<ProgressPage>();

        builder.Services.AddSingleton<ProblemChatPage>();
        builder.Services.AddSingleton<ParentChatPage>();

        builder.Services.AddSingleton<ParentGuidancePage>();

        builder.Services.AddSingleton<ProblemEducationPage>();
        builder.Services.AddSingleton<ParentEducationPage>();
        builder.Services.AddSingleton<FriendEducationPage>();

        foreach (var page in RouteRegistrar.DetailPages.Values)
        {
            builder.Services.AddTransient(page);
        }

        return builder.Build();
    }

    private static void ConfigureAddress(IServiceProvider services, HttpClient client) =>
        client.BaseAddress = services.GetRequiredService<ApiOptions>().BaseAddress;
}
