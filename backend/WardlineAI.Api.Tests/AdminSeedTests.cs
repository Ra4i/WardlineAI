using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using WardlineAI.Api.Extensions;

namespace WardlineAI.Api.Tests;

// The only way an admin comes into being. Mirrors JurySeedTests, because this
// command has the same obligations: idempotent, refuses rather than half-runs,
// and never prints a password.
[Collection(nameof(PostgresCollection))]
public class AdminSeedTests(PostgresFixture fixture)
{
    private const string Password = "an-admin-password-long-enough";

    // --- what it creates ---------------------------------------------------------

    [Fact]
    public async Task It_creates_one_account_with_the_admin_role()
    {
        var username = UniqueUsername();

        using var factory = CreateFactory(username);

        var (exitCode, output) = await RunAsync(factory, username);

        Assert.Equal(0, exitCode);

        await using var context = fixture.CreateContext();
        var user = await context.Users.SingleAsync(
            row => row.NormalizedUsername == username.ToLowerInvariant());

        Assert.Equal(UserRole.Admin, user.Role);
        Assert.Equal(username, user.Username);
        Assert.NotNull(user.PasswordHash);
        Assert.True(user.IsActive);
        Assert.Null(user.DeletedAt);

        Assert.Contains("created", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_account_it_creates_can_log_in_and_the_token_carries_the_role()
    {
        var username = UniqueUsername();

        using var factory = CreateFactory(username);
        await RunAsync(factory, username);

        var response = await factory.CreateClient()
            .PostAsJsonAsync("/auth/login", new CredentialsRequest(username, Password));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.NotNull(session);

        var claims = new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler()
            .ReadJsonWebToken(session.SessionToken)
            .Claims;

        Assert.Contains(
            claims,
            claim => string.Equals(claim.Type, UserRoles.ClaimType, StringComparison.Ordinal)
                && string.Equals(claim.Value, UserRoles.Admin, StringComparison.Ordinal));
    }

    [Fact]
    public async Task It_does_not_give_the_admin_a_mode_so_the_app_would_still_ask()
    {
        var username = UniqueUsername();

        using var factory = CreateFactory(username);
        await RunAsync(factory, username);

        await using var context = fixture.CreateContext();
        var user = await context.Users.SingleAsync(
            row => row.NormalizedUsername == username.ToLowerInvariant());

        Assert.Null(user.Mode);
    }

    // --- idempotence -------------------------------------------------------------

    [Fact]
    public async Task Running_it_twice_leaves_one_account_not_two()
    {
        var username = UniqueUsername();

        using var factory = CreateFactory(username);

        var (first, _) = await RunAsync(factory, username);
        var (second, output) = await RunAsync(factory, username);

        Assert.Equal(0, first);
        Assert.Equal(0, second);

        await using var context = fixture.CreateContext();

        Assert.Equal(
            1,
            await context.Users.CountAsync(row => row.NormalizedUsername == username.ToLowerInvariant()));

        Assert.Contains("password reset", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_second_run_keeps_the_same_user_id_so_nothing_authored_is_lost()
    {
        var username = UniqueUsername();

        using var factory = CreateFactory(username);
        await RunAsync(factory, username);

        Guid before;
        await using (var context = fixture.CreateContext())
        {
            before = (await context.Users.SingleAsync(
                row => row.NormalizedUsername == username.ToLowerInvariant())).Id;
        }

        await RunAsync(factory, username);

        await using var after = fixture.CreateContext();

        Assert.Equal(
            before,
            (await after.Users.SingleAsync(row => row.NormalizedUsername == username.ToLowerInvariant())).Id);
    }

    [Fact]
    public async Task A_second_run_with_a_new_password_is_how_the_password_is_changed()
    {
        var username = UniqueUsername();

        using var factory = CreateFactory(username);
        await RunAsync(factory, username);

        const string replacement = "a-brand-new-admin-password";

        using var withNewPassword = CreateFactory(username, replacement);
        Assert.Equal(0, (await RunAsync(withNewPassword, username, replacement)).ExitCode);

        var client = factory.CreateClient();

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PostAsJsonAsync("/auth/login", new CredentialsRequest(username, replacement)))
                .StatusCode);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/auth/login", new CredentialsRequest(username, Password)))
                .StatusCode);
    }

    // Promotion is an operator action on the server and nothing else: there is
    // no endpoint that does this.
    [Fact]
    public async Task Pointing_it_at_an_existing_ordinary_account_promotes_that_account_in_place()
    {
        var username = UniqueUsername();

        using var factory = CreateFactory(username);

        // An ordinary account first, claimed the way a user would.
        var session = await factory.CreateClient().PostAsync("/session", null);
        session.EnsureSuccessStatusCode();
        var created = (await session.Content.ReadFromJsonAsync<SessionResponse>())!;

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", created.SessionToken);

        (await client.PostAsJsonAsync("/account/claim", new CredentialsRequest(username, Password)))
            .EnsureSuccessStatusCode();

        var (exitCode, output) = await RunAsync(factory, username);

        Assert.Equal(0, exitCode);
        Assert.Contains("promoted", output, StringComparison.Ordinal);

        await using var context = fixture.CreateContext();
        var user = await context.Users.SingleAsync(row => row.Id == Guid.Parse(created.UserId));

        Assert.Equal(UserRole.Admin, user.Role);
    }

    // --- refusals ----------------------------------------------------------------

    [Fact]
    public async Task With_no_environment_variables_it_refuses_and_names_both()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);

        var (exitCode, output) = await RunWithAsync(factory, new Dictionary<string, string?>());

        Assert.Equal(1, exitCode);

        foreach (var variable in AdminAccountSeeder.AllVariables)
        {
            Assert.Contains(variable, output, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("WARDLINE_ADMIN_USERNAME")]
    [InlineData("WARDLINE_ADMIN_PASSWORD")]
    public async Task One_missing_variable_is_enough_to_refuse_and_nothing_is_written(string missing)
    {
        var username = UniqueUsername();

        var settings = Settings(username);
        settings.Remove(missing);

        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString, configurationOverrides: settings);

        var (exitCode, output) = await RunWithAsync(factory, settings);

        Assert.Equal(1, exitCode);
        Assert.Contains(missing, output, StringComparison.Ordinal);

        await using var context = fixture.CreateContext();
        Assert.Equal(
            0,
            await context.Users.CountAsync(row => row.NormalizedUsername == username.ToLowerInvariant()));
    }

    [Theory]
    [InlineData("short")]
    [InlineData("")]
    [InlineData("1234567")]
    public async Task A_weak_or_missing_password_is_refused_and_nothing_is_written(string password)
    {
        var username = UniqueUsername();

        var settings = Settings(username, password);

        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString, configurationOverrides: settings);

        var (exitCode, output) = await RunWithAsync(factory, settings);

        Assert.Equal(1, exitCode);
        Assert.Contains(AdminAccountSeeder.PasswordVariable, output, StringComparison.Ordinal);

        await using var context = fixture.CreateContext();
        Assert.Equal(
            0,
            await context.Users.CountAsync(row => row.NormalizedUsername == username.ToLowerInvariant()));
    }

    [Fact]
    public async Task A_username_that_fails_the_policy_refuses_and_names_the_variable_not_the_value()
    {
        var settings = Settings("not a legal username!");

        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString, configurationOverrides: settings);

        var (exitCode, output) = await RunWithAsync(factory, settings);

        Assert.Equal(1, exitCode);
        Assert.Contains(AdminAccountSeeder.UsernameVariable, output, StringComparison.Ordinal);
        Assert.DoesNotContain("not a legal username!", output, StringComparison.Ordinal);
    }

    // --- what it never prints ----------------------------------------------------

    [Fact]
    public async Task No_password_reaches_the_output_on_success()
    {
        var username = UniqueUsername();

        using var factory = CreateFactory(username);

        var (_, output) = await RunAsync(factory, username);

        Assert.DoesNotContain(Password, output, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task No_password_reaches_the_output_on_a_refusal_either()
    {
        var settings = Settings("!!", Password);

        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString, configurationOverrides: settings);

        var (_, output) = await RunWithAsync(factory, settings);

        Assert.DoesNotContain(Password, output, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task No_hash_reaches_the_output()
    {
        var username = UniqueUsername();

        using var factory = CreateFactory(username);
        var (_, output) = await RunAsync(factory, username);

        await using var context = fixture.CreateContext();
        var hash = (await context.Users.SingleAsync(
            row => row.NormalizedUsername == username.ToLowerInvariant())).PasswordHash!;

        Assert.DoesNotContain(hash, output, StringComparison.Ordinal);
    }

    // --- arguments ---------------------------------------------------------------

    [Fact]
    public async Task Other_arguments_are_not_this_command_so_the_app_would_start_normally()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);

        Assert.Null(await SeedAdminCommand.RunIfRequestedAsync(
            [], factory.Services, Configuration(factory), new StringWriter()));

        Assert.Null(await SeedAdminCommand.RunIfRequestedAsync(
            ["seed-jury"], factory.Services, Configuration(factory), new StringWriter()));
    }

    // The same trap the jury command documents: the image's ENTRYPOINT is
    // already `dotnet WardlineAI.Api.dll`, so the command name has to come
    // first or nothing runs and the web host starts instead.
    [Fact]
    public async Task The_command_name_has_to_come_first_or_this_is_not_the_command()
    {
        var username = UniqueUsername();

        using var factory = CreateFactory(username);

        Assert.Null(await SeedAdminCommand.RunIfRequestedAsync(
            ["dotnet", "WardlineAI.Api.dll", SeedAdminCommand.Name],
            factory.Services,
            Configuration(factory),
            new StringWriter()));

        await using var context = fixture.CreateContext();
        Assert.Equal(
            0,
            await context.Users.CountAsync(row => row.NormalizedUsername == username.ToLowerInvariant()));
    }

    [Fact]
    public async Task An_unrecognised_argument_is_refused_with_the_usage()
    {
        var username = UniqueUsername();

        using var factory = CreateFactory(username);

        var writer = new StringWriter();
        var exitCode = await SeedAdminCommand.RunIfRequestedAsync(
            ["seed-admin", "--force"], factory.Services, Configuration(factory), writer);

        Assert.Equal(2, exitCode);
        Assert.Contains("Usage", writer.ToString(), StringComparison.Ordinal);
    }

    // --- running it the way production does --------------------------------------

    // The command as docker-compose would invoke it: a separate process, the
    // published assembly, the values in the environment and nowhere else.
    [Fact]
    public async Task It_runs_as_its_own_process_with_the_values_only_in_the_environment()
    {
        var username = UniqueUsername();

        var (exitCode, output) = await RunProcessAsync(username);

        Assert.Equal(0, exitCode);
        Assert.Contains("created", output, StringComparison.Ordinal);
        Assert.DoesNotContain(Password, output, StringComparison.OrdinalIgnoreCase);

        await using var context = fixture.CreateContext();
        var user = await context.Users.SingleAsync(
            row => row.NormalizedUsername == username.ToLowerInvariant());

        Assert.Equal(UserRole.Admin, user.Role);
    }

    [Fact]
    public async Task As_its_own_process_with_nothing_set_it_refuses_and_exits_nonzero()
    {
        var (exitCode, output) = await RunProcessAsync(username: null);

        Assert.Equal(1, exitCode);
        Assert.Contains(AdminAccountSeeder.UsernameVariable, output, StringComparison.Ordinal);
    }

    // --- helpers -----------------------------------------------------------------

    private static string UniqueUsername() => "ad" + Guid.NewGuid().ToString("N")[..10];

    private static Dictionary<string, string?> Settings(string username, string password = Password) =>
        new()
        {
            [AdminAccountSeeder.UsernameVariable] = username,
            [AdminAccountSeeder.PasswordVariable] = password,
        };

    private WardlineApiFactory CreateFactory(string username, string password = Password) =>
        new(
            connectionString: fixture.ConnectionString,
            configurationOverrides: Settings(username, password));

    private static Task<(int ExitCode, string Output)> RunAsync(
        WardlineApiFactory factory, string username, string password = Password) =>
        RunWithAsync(factory, Settings(username, password));

    private static async Task<(int ExitCode, string Output)> RunWithAsync(
        WardlineApiFactory factory, IDictionary<string, string?> settings)
    {
        var writer = new StringWriter();

        var configuration = new ConfigurationBuilder()
            .AddConfiguration(Configuration(factory))
            .AddInMemoryCollection(settings)
            .Build();

        var exitCode = await SeedAdminCommand.RunIfRequestedAsync(
            ["seed-admin"], factory.Services, configuration, writer);

        return (Assert.IsType<int>(exitCode), writer.ToString());
    }

    private static IConfiguration Configuration(WardlineApiFactory factory) =>
        (IConfiguration)factory.Services.GetService(typeof(IConfiguration))!;

    private async Task<(int ExitCode, string Output)> RunProcessAsync(string? username)
    {
        var assembly = typeof(Program).Assembly.Location;

        var start = new System.Diagnostics.ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Path.GetDirectoryName(assembly)!,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        start.ArgumentList.Add(assembly);
        start.ArgumentList.Add(SeedAdminCommand.Name);

        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        start.Environment["Database__ConnectionString"] = fixture.ConnectionString;
        start.Environment["Database__AutoMigrate"] = "false";
        start.Environment["Jwt__SigningKey"] = "a-test-signing-key-of-at-least-32-characters";
        start.Environment["Encryption__Key"] = "dGVzdC1lbmNyeXB0aW9uLWtleS0zMi1ieXRlcyEhISE=";
        start.Environment["AiService__BaseUrl"] = "http://ai-service.invalid";
        start.Environment["AiService__ApiKey"] = "test-only-ai-service-api-key";

        // Low, so hashing does not dominate the test's runtime.
        start.Environment["Accounts__PasswordIterationCount"] = "10000";

        if (username is not null)
        {
            foreach (var (key, value) in Settings(username))
            {
                start.Environment[key] = value;
            }
        }

        using var process = System.Diagnostics.Process.Start(start)!;

        var output = await process.StandardOutput.ReadToEndAsync()
            + await process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync();

        return (process.ExitCode, output);
    }
}
