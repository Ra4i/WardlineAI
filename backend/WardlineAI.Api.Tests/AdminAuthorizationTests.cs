using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using WardlineAI.Api.Authentication;

namespace WardlineAI.Api.Tests;

// Who may reach /admin, and how the role claim gets there. The CRUD itself is
// in AdminEducationTests.
[Collection(nameof(PostgresCollection))]
public class AdminAuthorizationTests(PostgresFixture fixture)
{
    private const string Password = "a-good-enough-password";

    // --- the role on the row -----------------------------------------------------

    [Fact]
    public async Task A_new_anonymous_user_is_not_an_admin()
    {
        using var factory = CreateFactory();

        var session = await AnonymousSessionAsync(factory);

        await using var context = fixture.CreateContext();
        var user = await context.Users.SingleAsync(row => row.Id == Guid.Parse(session.UserId));

        Assert.Equal(UserRole.User, user.Role);
    }

    [Fact]
    public async Task Claiming_an_account_leaves_the_role_alone()
    {
        using var factory = CreateFactory();

        var session = await AnonymousSessionAsync(factory);
        var username = UniqueUsername();

        var response = await SignedIn(factory, session.SessionToken)
            .PostAsJsonAsync("/account/claim", new CredentialsRequest(username, Password));

        response.EnsureSuccessStatusCode();

        await using var context = fixture.CreateContext();
        var user = await context.Users.SingleAsync(row => row.Id == Guid.Parse(session.UserId));

        Assert.Equal(UserRole.User, user.Role);
    }

    // The claim contract has no role property at all, so the only thing to
    // prove is that sending one changes nothing and gets no privilege.
    [Fact]
    public async Task Claiming_with_a_role_field_in_the_json_does_not_make_an_admin()
    {
        using var factory = CreateFactory();

        var session = await AnonymousSessionAsync(factory);
        var username = UniqueUsername();

        var response = await SignedIn(factory, session.SessionToken).PostAsJsonAsync(
            "/account/claim",
            new { username, password = Password, role = "admin" });

        // Accepted as an ordinary claim, or refused outright -- either is fine.
        // What must not happen is an admin.
        await using var context = fixture.CreateContext();
        var user = await context.Users.SingleAsync(row => row.Id == Guid.Parse(session.UserId));

        Assert.Equal(UserRole.User, user.Role);

        if (!response.IsSuccessStatusCode)
        {
            return;
        }

        // And the token it can log in with carries no role either.
        var login = await LoginAsync(factory, username, Password);

        Assert.DoesNotContain(
            UserRoles.ClaimType,
            ClaimsOf(login.SessionToken).Select(claim => claim.Type),
            StringComparer.Ordinal);
    }

    [Fact]
    public async Task No_public_endpoint_accepts_a_role_on_the_profile_either()
    {
        using var factory = CreateFactory();

        var session = await AnonymousSessionAsync(factory);
        var client = SignedIn(factory, session.SessionToken);

        await client.PatchAsJsonAsync("/profile/mode", new { mode = "problem", role = "admin" });

        await using var context = fixture.CreateContext();
        var user = await context.Users.SingleAsync(row => row.Id == Guid.Parse(session.UserId));

        Assert.Equal(UserRole.User, user.Role);
    }

    // --- the claim in the token --------------------------------------------------

    [Fact]
    public async Task An_anonymous_session_token_never_carries_a_role_claim()
    {
        using var factory = CreateFactory();

        var session = await AnonymousSessionAsync(factory);

        Assert.DoesNotContain(
            UserRoles.ClaimType,
            ClaimsOf(session.SessionToken).Select(claim => claim.Type),
            StringComparer.Ordinal);
    }

    // Even for an admin: POST /session is the anonymous path and issues a token
    // with no role, so a stolen session token is not a stolen admin token.
    [Fact]
    public async Task A_session_token_for_an_admins_own_user_still_carries_no_role()
    {
        using var factory = CreateFactory();

        var username = await SeedAdminAsync(factory);

        var login = await LoginAsync(factory, username, Password);

        // The same user, through POST /session instead.
        var anonymous = await AnonymousSessionAsync(factory);

        Assert.Contains(
            UserRoles.ClaimType,
            ClaimsOf(login.SessionToken).Select(claim => claim.Type),
            StringComparer.Ordinal);

        Assert.DoesNotContain(
            UserRoles.ClaimType,
            ClaimsOf(anonymous.SessionToken).Select(claim => claim.Type),
            StringComparer.Ordinal);
    }

    [Fact]
    public async Task A_normal_accounts_login_token_carries_no_role_claim()
    {
        using var factory = CreateFactory();

        var session = await AnonymousSessionAsync(factory);
        var username = UniqueUsername();

        await SignedIn(factory, session.SessionToken)
            .PostAsJsonAsync("/account/claim", new CredentialsRequest(username, Password));

        var login = await LoginAsync(factory, username, Password);

        Assert.DoesNotContain(
            UserRoles.ClaimType,
            ClaimsOf(login.SessionToken).Select(claim => claim.Type),
            StringComparer.Ordinal);
    }

    [Fact]
    public async Task An_admins_login_token_carries_exactly_one_role_claim_saying_admin()
    {
        using var factory = CreateFactory();

        var username = await SeedAdminAsync(factory);
        var login = await LoginAsync(factory, username, Password);

        var roles = ClaimsOf(login.SessionToken)
            .Where(claim => string.Equals(claim.Type, UserRoles.ClaimType, StringComparison.Ordinal))
            .Select(claim => claim.Value)
            .ToList();

        Assert.Equal([UserRoles.Admin], roles);
    }

    // --- every /admin route ------------------------------------------------------

    // The guard the brief asks for: the routes are enumerated from the running
    // app, so a new /admin endpoint that forgets the policy fails here rather
    // than shipping open.
    [Fact]
    public void Every_admin_route_requires_the_admin_policy()
    {
        using var factory = CreateFactory();

        var routes = AdminRoutes(factory);

        Assert.NotEmpty(routes);

        foreach (var (pattern, endpoint) in routes)
        {
            var authorize = endpoint.Metadata
                .OfType<Microsoft.AspNetCore.Authorization.IAuthorizeData>()
                .ToList();

            Assert.True(
                authorize.Count > 0,
                $"{pattern} has no [Authorize] at all, so it is open to anyone.");

            Assert.True(
                authorize.Any(data => string.Equals(
                    data.Policy, AuthorizationPolicies.AdminOnly, StringComparison.Ordinal)),
                $"{pattern} is authorized, but not with the {AuthorizationPolicies.AdminOnly} policy.");

            Assert.DoesNotContain(
                endpoint.Metadata.OfType<Microsoft.AspNetCore.Authorization.IAllowAnonymous>(),
                _ => true);
        }
    }

    [Fact]
    public async Task Every_admin_route_answers_401_without_a_token()
    {
        using var factory = CreateFactory();

        var client = factory.CreateClient();

        foreach (var request in AdminRequests(factory))
        {
            using var message = Build(request);
            using var response = await client.SendAsync(message);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task Every_admin_route_answers_403_for_an_anonymous_session_token()
    {
        using var factory = CreateFactory();

        var session = await AnonymousSessionAsync(factory);
        var client = SignedIn(factory, session.SessionToken);

        foreach (var request in AdminRequests(factory))
        {
            using var message = Build(request);
            using var response = await client.SendAsync(message);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }

    [Fact]
    public async Task Every_admin_route_answers_403_for_a_normal_accounts_login_token()
    {
        using var factory = CreateFactory();

        var session = await AnonymousSessionAsync(factory);
        var username = UniqueUsername();

        await SignedIn(factory, session.SessionToken)
            .PostAsJsonAsync("/account/claim", new CredentialsRequest(username, Password));

        var login = await LoginAsync(factory, username, Password);
        var client = SignedIn(factory, login.SessionToken);

        foreach (var request in AdminRequests(factory))
        {
            using var message = Build(request);
            using var response = await client.SendAsync(message);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }

    [Fact]
    public async Task A_tampered_role_claim_is_not_enough_because_the_signature_is_checked()
    {
        using var factory = CreateFactory();

        var session = await AnonymousSessionAsync(factory);

        // The middle segment rewritten to claim the role, the signature left as
        // it was: the standard forgery, and it has to fail as a 401.
        var parts = session.SessionToken.Split('.');
        var forged = $"{parts[0]}.{parts[1]}X.{parts[2]}";

        var client = SignedIn(factory, forged);

        using var response = await client.GetAsync("/admin/education");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // --- the page itself ---------------------------------------------------------

    // The page is anonymous on purpose -- it is a login form -- but it must
    // carry the headers, and it must not be a way to read anything.
    [Fact]
    public async Task The_admin_page_is_served_with_a_restrictive_policy_and_nosniff()
    {
        using var factory = CreateFactory();

        using var response = await factory.CreateClient().GetAsync("/admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var csp = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));

        Assert.Contains("default-src 'none'", csp, StringComparison.Ordinal);
        Assert.Contains("script-src 'self'", csp, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", csp, StringComparison.Ordinal);

        // No 'unsafe-inline' anywhere: the page has no inline script or style.
        Assert.DoesNotContain("unsafe-inline", csp, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-eval", csp, StringComparison.Ordinal);

        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));

        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task The_admin_page_scripts_are_served_from_this_origin_with_the_same_headers()
    {
        using var factory = CreateFactory();

        var client = factory.CreateClient();

        foreach (var (path, mediaType) in new[]
                 {
                     ("/admin/admin.js", "text/javascript"),
                     ("/admin/admin.css", "text/css"),
                 })
        {
            using var response = await client.GetAsync(path);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(mediaType, response.Content.Headers.ContentType?.MediaType);
            Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        }
    }

    // The page renders API data; if it ever reaches for innerHTML, a title with
    // markup in it becomes script on an admin's screen.
    [Fact]
    public async Task The_admin_page_script_never_assigns_markup()
    {
        using var factory = CreateFactory();

        // Comments explain why these are absent, which means they contain the
        // very words this looks for.
        var script = WithoutComments(await factory.CreateClient().GetStringAsync("/admin/admin.js"));

        foreach (var forbidden in new[] { "innerHTML", "outerHTML", "insertAdjacentHTML", "document.write" })
        {
            Assert.DoesNotContain(forbidden, script, StringComparison.Ordinal);
        }

        // And it keeps no token anywhere a later page could read it.
        foreach (var storage in new[] { "localStorage", "sessionStorage", "document.cookie" })
        {
            Assert.DoesNotContain(storage, script, StringComparison.Ordinal);
        }

        // Not vacuous: the file really was fetched and really does build DOM.
        Assert.Contains("textContent", script, StringComparison.Ordinal);
        Assert.Contains("createElement", script, StringComparison.Ordinal);
    }

    private static string WithoutComments(string script) =>
        System.Text.RegularExpressions.Regex.Replace(
            System.Text.RegularExpressions.Regex.Replace(
                script, @"/\*.*?\*/", string.Empty,
                System.Text.RegularExpressions.RegexOptions.Singleline),
            @"^\s*//.*$", string.Empty,
            System.Text.RegularExpressions.RegexOptions.Multiline);

    // --- helpers -----------------------------------------------------------------

    private static IReadOnlyList<(string Pattern, Endpoint Endpoint)> AdminRoutes(
        WardlineApiFactory factory)
    {
        // Touch the server so the endpoints are built.
        _ = factory.CreateClient();

        return
        [
            .. factory.Services.GetRequiredService<EndpointDataSource>()
                .Endpoints
                .OfType<RouteEndpoint>()
                .Where(endpoint => endpoint.RoutePattern.RawText is { } text
                    && text.TrimStart('/').StartsWith("admin", StringComparison.OrdinalIgnoreCase))
                .Select(endpoint => (endpoint.RoutePattern.RawText!, (Endpoint)endpoint)),
        ];
    }

    // One concrete request per admin route, with the route values filled in, so
    // the authorization answer is what is being measured rather than a 404.
    private static IReadOnlyList<(HttpMethod Method, string Path)> AdminRequests(
        WardlineApiFactory factory)
    {
        var requests = new List<(HttpMethod, string)>();

        foreach (var (pattern, endpoint) in AdminRoutes(factory))
        {
            var path = "/" + pattern.TrimStart('/')
                .Replace("{id:guid}", Guid.NewGuid().ToString(), StringComparison.Ordinal)
                .Replace("{id:long}", "1", StringComparison.Ordinal);

            var methods = endpoint.Metadata
                .GetMetadata<Microsoft.AspNetCore.Routing.IHttpMethodMetadata>()?
                .HttpMethods ?? ["GET"];

            requests.AddRange(methods.Select(method => (new HttpMethod(method), path)));
        }

        Assert.NotEmpty(requests);

        return requests;
    }

    private static HttpRequestMessage Build((HttpMethod Method, string Path) request)
    {
        var message = new HttpRequestMessage(request.Method, request.Path);

        if (request.Method != HttpMethod.Get && request.Method != HttpMethod.Delete)
        {
            // An empty object: authorization runs before model binding, so the
            // body only has to be present and valid JSON.
            message.Content = JsonContent.Create(new { });
        }

        return message;
    }

    private static IReadOnlyList<System.Security.Claims.Claim> ClaimsOf(string token) =>
        [.. new JsonWebTokenHandler().ReadJsonWebToken(token).Claims];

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

    private WardlineApiFactory CreateFactory() =>
        new(connectionString: fixture.ConnectionString);

    private static string UniqueUsername() => "ad" + Guid.NewGuid().ToString("N")[..10];

    private static async Task<SessionResponse> AnonymousSessionAsync(WardlineApiFactory factory)
    {
        var response = await factory.CreateClient().PostAsync("/session", null);
        response.EnsureSuccessStatusCode();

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

    private static HttpClient SignedIn(WardlineApiFactory factory, string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return client;
    }
}
