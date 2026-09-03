using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Tests;

// Builds the same object graph MauiProgram does, against a fake API. Held
// together in one place so a test can rebuild only the parts that a restart
// would lose — the services — while keeping the store and the API.
public sealed class ClientHarness(FakeSessionApi api, FakeSessionStore store)
{
    public FakeSessionApi Api { get; } = api;

    public FakeSessionStore Store { get; } = store;

    public static ClientHarness Create() => new(new FakeSessionApi(), new FakeSessionStore());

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

        return new Services(
            session,
            profile,
            new PreferencesService(api),
            new RiskAssessmentService(api),
            new ActionPlanService(api),
            new StartupRouter(session, profile));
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
        StartupRouter Router);
}
