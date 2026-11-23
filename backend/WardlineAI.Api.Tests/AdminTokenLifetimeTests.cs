using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;

namespace WardlineAI.Api.Tests;

// An admin token is the only one that can change what every user of the app
// reads, and the only one that lives in a browser, so it expires in an hour
// instead of ninety days. Nothing else changes lifetime.
[Collection(nameof(PostgresCollection))]
public class AdminTokenLifetimeTests(PostgresFixture fixture)
{
    private const string Password = "a-good-enough-password";

    // The real clock, to the second. Pinning it to a fixed date in the past
    // would make every admin token expired before it was used, because the
    // token is validated against the wall clock and only issued against this.
    // Whole seconds because a JWT's exp is in whole seconds.
    private static readonly DateTimeOffset Now = new(
        DateTimeOffset.UtcNow.Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond,
        TimeSpan.Zero);

    // --- the default ---------------------------------------------------------

    [Fact]
    public async Task An_admin_token_expires_in_sixty_minutes_by_default()
    {
        using var factory = CreateFactory();

        var username = await SeedAdminAsync(factory);
        var session = await LoginAsync(factory, username, Password);

        Assert.Equal(Now.AddMinutes(60), session.ExpiresAt);
    }

    [Fact]
    public async Task And_the_token_itself_says_so_not_just_the_response()
    {
        using var factory = CreateFactory();

        var username = await SeedAdminAsync(factory);
        var session = await LoginAsync(factory, username, Password);

        Assert.Equal(Now.AddMinutes(60), ExpiryOf(session.SessionToken));
    }

    // --- what does not change -----------------------------------------------

    [Fact]
    public async Task A_normal_accounts_login_token_keeps_the_ninety_day_lifetime()
    {
        using var factory = CreateFactory();

        var username = await ClaimAsync(factory);
        var session = await LoginAsync(factory, username, Password);

        Assert.Equal(Now.AddDays(90), session.ExpiresAt);
        Assert.Equal(Now.AddDays(90), ExpiryOf(session.SessionToken));
    }

    [Fact]
    public async Task An_anonymous_session_token_keeps_the_ninety_day_lifetime()
    {
        using var factory = CreateFactory();

        var session = await AnonymousSessionAsync(factory);

        Assert.Equal(Now.AddDays(90), session.ExpiresAt);
        Assert.Equal(Now.AddDays(90), ExpiryOf(session.SessionToken));
    }

    // The anonymous path cannot shorten anybody's token, admin or not: for an
    // anonymous user the token is the only key to their own data.
    [Fact]
    public async Task An_admins_own_session_token_keeps_the_long_lifetime_too()
    {
        using var factory = CreateFactory();

        var username = await SeedAdminAsync(factory);

        var login = await LoginAsync(factory, username, Password);
        var anonymous = await AnonymousSessionAsync(factory);

        Assert.Equal(Now.AddMinutes(60), login.ExpiresAt);
        Assert.Equal(Now.AddDays(90), anonymous.ExpiresAt);
    }

    [Fact]
    public async Task Refreshing_a_session_does_not_hand_out_an_admin_lifetime()
    {
        using var factory = CreateFactory();

        var username = await SeedAdminAsync(factory);
        var login = await LoginAsync(factory, username, Password);

        // GET /session re-issues through the anonymous path.
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.SessionToken);

        var refreshed = await client.GetFromJsonAsync<SessionResponse>("/session");

        Assert.NotNull(refreshed);
        Assert.Equal(Now.AddDays(90), refreshed.ExpiresAt);
    }

    // --- configurable --------------------------------------------------------

    [Theory]
    [InlineData(5)]
    [InlineData(15)]
    [InlineData(120)]
    [InlineData(1440)]
    public async Task The_admin_lifetime_comes_from_configuration(int minutes)
    {
        using var factory = CreateFactory(
            new Dictionary<string, string?>
            {
                ["Jwt:AdminTokenLifetimeMinutes"] = minutes.ToString(),
            });

        var username = await SeedAdminAsync(factory);
        var session = await LoginAsync(factory, username, Password);

        Assert.Equal(Now.AddMinutes(minutes), session.ExpiresAt);
    }

    [Fact]
    public async Task Changing_the_admin_lifetime_leaves_everyone_elses_alone()
    {
        using var factory = CreateFactory(
            new Dictionary<string, string?>
            {
                ["Jwt:AdminTokenLifetimeMinutes"] = "5",
            });

        var normal = await LoginAsync(factory, await ClaimAsync(factory), Password);

        Assert.Equal(Now.AddDays(90), normal.ExpiresAt);
    }

    // Out of [Range(1, 1440)]: the option is validated on start, so a bad value
    // stops the app rather than quietly issuing a token that never expires.
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1441")]
    public void An_impossible_admin_lifetime_refuses_to_start(string minutes)
    {
        using var factory = CreateFactory(
            new Dictionary<string, string?>
            {
                ["Jwt:AdminTokenLifetimeMinutes"] = minutes,
            });

        Assert.ThrowsAny<Exception>(() => factory.CreateClient());
    }

    // --- the page says so ----------------------------------------------------

    // The lifetime is only half of it: an hour means an admin will meet the
    // expiry mid-edit, so the page has to say what happened.
    [Fact]
    public async Task The_admin_page_has_a_bulgarian_message_for_an_expired_session()
    {
        using var factory = CreateFactory();

        var script = await factory.CreateClient().GetStringAsync("/admin/admin.js");

        Assert.Contains("Сесията изтече", script, StringComparison.Ordinal);
        Assert.Contains("Влез отново", script, StringComparison.Ordinal);

        // Shown on a 401 specifically, rather than only on a deliberate logout.
        Assert.Contains("response.status === 401", script, StringComparison.Ordinal);
        Assert.Contains("sessionExpired", script, StringComparison.Ordinal);
    }

    // A dropped connection gives fetch no response at all; the browser's own
    // message for that is in English.
    [Fact]
    public async Task The_admin_page_has_a_bulgarian_message_for_a_dead_connection_too()
    {
        using var factory = CreateFactory();

        var script = await factory.CreateClient().GetStringAsync("/admin/admin.js");

        Assert.Contains("Няма връзка със сървъра", script, StringComparison.Ordinal);
    }

    // --- helpers -------------------------------------------------------------

    private WardlineApiFactory CreateFactory(IReadOnlyDictionary<string, string?>? overrides = null) =>
        new(
            connectionString: fixture.ConnectionString,
            configurationOverrides: overrides,
            timeProvider: new FixedTimeProvider(Now));

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    // The JWT's own exp, so this is what a validator would act on rather than
    // what the response body claims.
    private static DateTimeOffset ExpiryOf(string token) =>
        DateTimeOffset.FromUnixTimeSeconds(
            long.Parse(new JsonWebTokenHandler().ReadJsonWebToken(token).GetClaim("exp").Value));

    private static string UniqueUsername() => "ad" + Guid.NewGuid().ToString("N")[..10];

    private async Task<string> SeedAdminAsync(WardlineApiFactory factory)
    {
        var username = UniqueUsername();

        using var scope = factory.Services.CreateScope();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [AdminAccountSeeder.UsernameVariable] = username,
                [AdminAccountSeeder.PasswordVariable] = Password,
            })
            .Build();

        await scope.ServiceProvider.GetRequiredService<AdminAccountSeeder>().SeedAsync(configuration);

        return username;
    }

    private static async Task<string> ClaimAsync(WardlineApiFactory factory)
    {
        var session = await AnonymousSessionAsync(factory);
        var username = UniqueUsername();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session.SessionToken);

        var response = await client.PostAsJsonAsync(
            "/account/claim", new CredentialsRequest(username, Password));

        response.EnsureSuccessStatusCode();

        return username;
    }

    private static async Task<SessionResponse> AnonymousSessionAsync(WardlineApiFactory factory)
    {
        var response = await factory.CreateClient().PostAsync("/session", null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<SessionResponse>())!;
    }

    private static async Task<SessionResponse> LoginAsync(
        WardlineApiFactory factory, string username, string password)
    {
        var response = await factory.CreateClient()
            .PostAsJsonAsync("/auth/login", new CredentialsRequest(username, password));

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<SessionResponse>())!;
    }
}
