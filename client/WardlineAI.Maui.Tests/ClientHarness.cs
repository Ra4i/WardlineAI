
namespace WardlineAI.Maui.Tests;

// Builds the same object graph MauiProgram does, against a fake API. Held
// together in one place so a test can rebuild only the parts that a restart
// would lose — the services — while keeping the store and the API.
public sealed class ClientHarness(FakeSessionApi api, FakeSessionStore store, FakeDisclaimerConsentStore disclaimer)
{
    public FakeSessionApi Api { get; } = api;

    public FakeSessionStore Store { get; } = store;

    // Defaults to already-accepted (see Create): almost every test here is
    // about something other than the disclaimer gate, and a device that has
    // already been through onboarding is the more representative default for
    // them. DisclaimerFlowTests builds its own harness with an unaccepted
    // store to exercise the gate itself.
    public FakeDisclaimerConsentStore Disclaimer { get; } = disclaimer;

    // Kept alongside the keystore for the same reason: a relaunch rebuilds the
    // services over it rather than starting with an empty disk.
    public FakeDiaryDraftStore Drafts { get; } = new();

    public static ClientHarness Create() =>
        new(new FakeSessionApi(), new FakeSessionStore(), new FakeDisclaimerConsentStore(accepted: true));

    // A relaunch: new services over the same keystore and the same server.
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

            // The draft store survives a relaunch, like the keystore does: it
            // is the phone's disk, not something a new process starts empty.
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
