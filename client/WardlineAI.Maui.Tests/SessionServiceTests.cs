using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Tests;

public class SessionServiceTests
{
    [Fact]
    public async Task First_launch_creates_a_session()
    {
        var api = new FakeSessionApi();
        var store = new FakeSessionStore();

        var session = await CreateService(api, store).InitializeAsync();

        Assert.Equal(1, api.SessionsCreated);
        Assert.NotEmpty(session.Token);
        Assert.Equal(session, await store.ReadAsync());
    }

    [Fact]
    public async Task Relaunching_reuses_the_stored_session_instead_of_creating_a_new_one()
    {
        var api = new FakeSessionApi();
        var store = new FakeSessionStore();

        var first = await CreateService(api, store).InitializeAsync();

        // A new SessionService with the same store is what a restart looks like.
        var second = await CreateService(api, store).InitializeAsync();

        Assert.Equal(1, api.SessionsCreated);
        Assert.Equal(first.UserId, second.UserId);
    }

    [Fact]
    public async Task Relaunching_stores_the_reissued_token()
    {
        var api = new FakeSessionApi();
        var store = new FakeSessionStore();

        var first = await CreateService(api, store).InitializeAsync();
        var second = await CreateService(api, store).InitializeAsync();

        // Reissue-on-use: same user, fresh token, and the new one is persisted.
        Assert.Equal(1, api.Refreshes);
        Assert.NotEqual(first.Token, second.Token);
        Assert.Equal(second, await store.ReadAsync());
    }

    [Fact]
    public async Task A_rejected_stored_token_is_discarded_and_replaced()
    {
        var api = new FakeSessionApi();
        var store = new FakeSessionStore();

        var first = await CreateService(api, store).InitializeAsync();
        api.RevokeAll();

        var second = await CreateService(api, store).InitializeAsync();

        Assert.Equal(2, api.SessionsCreated);
        Assert.Equal(1, store.Clears);
        Assert.NotEqual(first.UserId, second.UserId);
    }

    [Fact]
    public async Task Concurrent_callers_share_one_session()
    {
        var api = new FakeSessionApi();
        var service = CreateService(api, new FakeSessionStore());

        var tokens = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => service.GetTokenAsync()));

        Assert.Equal(1, api.SessionsCreated);
        Assert.Single(tokens.Distinct());
    }

    private static SessionService CreateService(FakeSessionApi api, FakeSessionStore store) =>
        new(new SessionClient(new HttpClient(api, disposeHandler: false)
        {
            BaseAddress = new Uri("http://api.test"),
        }), store);
}
