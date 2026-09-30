
namespace WardlineAI.Maui.Tests;

public sealed class ClientHarness(FakeSessionApi api, FakeSessionStore store, FakeDisclaimerConsentStore disclaimer)
{
    public FakeSessionApi Api { get; } = api;

    public FakeSessionStore Store { get; } = store;

    public FakeDisclaimerConsentStore Disclaimer { get; } = disclaimer;

    public FakeDiaryDraftStore Drafts { get; } = new();

    public static ClientHarness Create() =>
        new(new FakeSessionApi(), new FakeSessionStore(), new FakeDisclaimerConsentStore(accepted: true));

    public Services Launch()
    {
        var session = new SessionService(new SessionClient(Client()), Store);
        var authenticated = new HttpClient(
            new SessionAuthenticationHandler(session) { InnerHandler = Api })
        {
            BaseAddress = BaseAddress,
        };

        var api = new WardlineApiClient(authenticated);
        var profile = new ProfileService(api);
        var diary = new DiaryService(api);
        var insights = new DiaryInsightsService(api);

        return new Services(
            session,
            profile,
            new PreferencesService(api),
            new RiskAssessmentService(api),
            new ActionPlanService(api),
            diary,
            insights,

            new DiaryDraftSync(diary, Drafts),
            new StartupRouter(session, profile, Disclaimer),
            new TrustedContactsService(api),
            new SafeModeService(api),
            new CrisisResourcesService(api),
            new SosEventsService(api),
            new GamificationService(api));
    }

    private HttpClient Client() =>
        new(Api, disposeHandler: false) { BaseAddress = BaseAddress };

    private static Uri BaseAddress => new("http://api.test");

    public sealed record Services(
        SessionService Session,
        ProfileService Profile,
        PreferencesService Preferences,
        RiskAssessmentService Assessments,
        ActionPlanService Plans,
        DiaryService Diary,
        DiaryInsightsService Insights,
        DiaryDraftSync Drafts,
        StartupRouter Router,
        TrustedContactsService TrustedContacts,
        SafeModeService SafeMode,
        CrisisResourcesService CrisisResources,
        SosEventsService SosEvents,
        GamificationService Gamification);
}
