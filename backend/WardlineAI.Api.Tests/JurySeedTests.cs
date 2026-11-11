using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using WardlineAI.Api.Extensions;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class JurySeedTests(PostgresFixture fixture)
{
    private const string ProblemPassword = "jury-problem-password";
    private const string ParentPassword = "jury-parent-password";
    private const string FriendPassword = "jury-friend-password";

    // --- what it creates ---------------------------------------------------------

    [Fact]
    public async Task It_creates_one_account_per_mode_with_that_mode_already_set()
    {
        var names = UniqueNames();

        using var factory = CreateFactory(names);

        var (exitCode, output) = await RunAsync(factory, names);

        Assert.Equal(0, exitCode);

        await using var context = fixture.CreateContext();

        foreach (var (mode, expected) in new[]
                 {
                     (UserMode.Problem, names.Problem),
                     (UserMode.Parent, names.Parent),
                     (UserMode.Friend, names.Friend),
                 })
        {
            var user = await context.Users.SingleAsync(
                row => row.NormalizedUsername == expected.ToLowerInvariant());

            Assert.Equal(mode, user.Mode);
            Assert.Equal(expected, user.Username);
            Assert.NotNull(user.PasswordHash);
            Assert.True(user.IsActive);
            Assert.Null(user.DeletedAt);
        }

        Assert.Contains("3 created", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Each_account_can_be_logged_into_with_its_own_password()
    {
        var names = UniqueNames();

        using var factory = CreateFactory(names);
        await RunAsync(factory, names);

        foreach (var (username, password) in new[]
                 {
                     (names.Problem, ProblemPassword),
                     (names.Parent, ParentPassword),
                     (names.Friend, FriendPassword),
                 })
        {
            var response = await factory.CreateClient()
                .PostAsJsonAsync("/auth/login", new CredentialsRequest(username, password));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var session = await response.Content.ReadFromJsonAsync<SessionResponse>();
            Assert.NotNull(session);
            Assert.NotEmpty(session.SessionToken);
        }
    }

    [Fact]
    public async Task One_accounts_password_does_not_open_another_account()
    {
        var names = UniqueNames();

        using var factory = CreateFactory(names);
        await RunAsync(factory, names);

        var response = await factory.CreateClient()
            .PostAsJsonAsync("/auth/login", new CredentialsRequest(names.Parent, ProblemPassword));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // --- idempotence -------------------------------------------------------------

    [Fact]
    public async Task Running_it_twice_leaves_three_accounts_not_six()
    {
        var names = UniqueNames();

        using var factory = CreateFactory(names);

        var (first, _) = await RunAsync(factory, names);
        var (second, output) = await RunAsync(factory, names);

        Assert.Equal(0, first);
        Assert.Equal(0, second);

        await using var context = fixture.CreateContext();

        foreach (var username in names.All)
        {
            Assert.Equal(
                1,
                await context.Users.CountAsync(
                    row => row.NormalizedUsername == username.ToLowerInvariant()));
        }

        Assert.Contains("0 created", output, StringComparison.Ordinal);
        Assert.Contains("3 updated", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_second_run_keeps_the_same_user_id_so_nothing_demonstrated_is_lost()
    {
        var names = UniqueNames();

        using var factory = CreateFactory(names);
        await RunAsync(factory, names);

        Guid before;
        await using (var context = fixture.CreateContext())
        {
            before = (await context.Users.SingleAsync(
                row => row.NormalizedUsername == names.Problem.ToLowerInvariant())).Id;
        }

        await RunAsync(factory, names);

        await using var after = fixture.CreateContext();
        var user = await after.Users.SingleAsync(
            row => row.NormalizedUsername == names.Problem.ToLowerInvariant());

        Assert.Equal(before, user.Id);
    }

    [Fact]
    public async Task A_second_run_with_a_new_password_is_how_a_password_is_changed()
    {
        var names = UniqueNames();

        using var factory = CreateFactory(names);
        await RunAsync(factory, names);

        const string replacement = "a-brand-new-jury-password";

        using var withNewPassword = CreateFactory(names, problemPassword: replacement);
        Assert.Equal(0, (await RunAsync(withNewPassword, names, problemPassword: replacement)).ExitCode);

        var client = factory.CreateClient();

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PostAsJsonAsync("/auth/login", new CredentialsRequest(names.Problem, replacement)))
                .StatusCode);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/auth/login", new CredentialsRequest(names.Problem, ProblemPassword)))
                .StatusCode);
    }

    [Fact]
    public async Task A_second_run_puts_a_soft_deleted_jury_account_back()
    {
        var names = UniqueNames();

        using var factory = CreateFactory(names);
        await RunAsync(factory, names);

        await using (var context = fixture.CreateContext())
        {
            var user = await context.Users.SingleAsync(
                row => row.NormalizedUsername == names.Problem.ToLowerInvariant());

            user.IsActive = false;
            user.DeletedAt = DateTimeOffset.UtcNow;

            await context.SaveChangesAsync();
        }

        await RunAsync(factory, names);

        await using var after = fixture.CreateContext();
        var restored = await after.Users.SingleAsync(
            row => row.NormalizedUsername == names.Problem.ToLowerInvariant());

        Assert.True(restored.IsActive);
        Assert.Null(restored.DeletedAt);
    }

    // --- refusals ----------------------------------------------------------------

    [Fact]
    public async Task With_no_environment_variables_it_refuses_and_names_all_six()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);

        var (exitCode, output) = await RunWithAsync(factory, new Dictionary<string, string?>());

        Assert.Equal(1, exitCode);

        foreach (var variable in JuryAccountSeeder.AllVariables)
        {
            Assert.Contains(variable, output, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("WARDLINE_JURY_PROBLEM_USERNAME")]
    [InlineData("WARDLINE_JURY_PROBLEM_PASSWORD")]
    [InlineData("WARDLINE_JURY_PARENT_USERNAME")]
    [InlineData("WARDLINE_JURY_PARENT_PASSWORD")]
    [InlineData("WARDLINE_JURY_FRIEND_USERNAME")]
    [InlineData("WARDLINE_JURY_FRIEND_PASSWORD")]
    public async Task One_missing_variable_is_enough_to_refuse_and_nothing_is_written(string missing)
    {
        var names = UniqueNames();

        var settings = Settings(names);
        settings.Remove(missing);

        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString, configurationOverrides: settings);

        var (exitCode, output) = await RunWithAsync(factory, settings);

        Assert.Equal(1, exitCode);
        Assert.Contains(missing, output, StringComparison.Ordinal);

        await using var context = fixture.CreateContext();
        Assert.Equal(
            0, await context.Users.CountAsync(row => names.All.Contains(row.Username!)));
    }

    [Fact]
    public async Task A_password_that_fails_the_policy_refuses_before_anything_is_written()
    {
        var names = UniqueNames();

        var settings = Settings(names);
        settings["WARDLINE_JURY_FRIEND_PASSWORD"] = "short";

        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString, configurationOverrides: settings);

        var (exitCode, output) = await RunWithAsync(factory, settings);

        Assert.Equal(1, exitCode);
        Assert.Contains("WARDLINE_JURY_FRIEND_PASSWORD", output, StringComparison.Ordinal);

        // Not one and a half accounts: the first two are checked and written in
        // the same pass, so a refusal on the third leaves nothing behind.
        await using var context = fixture.CreateContext();
        Assert.Equal(0, await context.Users.CountAsync(row => names.All.Contains(row.Username!)));
    }

    [Fact]
    public async Task A_username_that_fails_the_policy_refuses_and_names_the_variable_not_the_value()
    {
        var names = UniqueNames();

        var settings = Settings(names);
        settings["WARDLINE_JURY_PARENT_USERNAME"] = "not a legal username!";

        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString, configurationOverrides: settings);

        var (exitCode, output) = await RunWithAsync(factory, settings);

        Assert.Equal(1, exitCode);
        Assert.Contains("WARDLINE_JURY_PARENT_USERNAME", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Three_usernames_that_normalize_to_one_are_refused_rather_than_overwriting_each_other()
    {
        var shared = "u" + Guid.NewGuid().ToString("N")[..10];

        var names = new JuryNames(shared, shared.ToUpperInvariant(), $"  {shared}  ");

        var settings = Settings(names);

        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString, configurationOverrides: settings);

        var (exitCode, output) = await RunWithAsync(factory, settings);

        Assert.Equal(1, exitCode);
        Assert.Contains("must differ", output, StringComparison.Ordinal);

        await using var context = fixture.CreateContext();
        Assert.Equal(
            0, await context.Users.CountAsync(row => row.NormalizedUsername == shared.ToLowerInvariant()));
    }

    // --- what it never prints ----------------------------------------------------

    [Fact]
    public async Task No_password_reaches_the_output_on_success()
    {
        var names = UniqueNames();

        using var factory = CreateFactory(names);

        var (_, output) = await RunAsync(factory, names);

        foreach (var password in new[] { ProblemPassword, ParentPassword, FriendPassword })
        {
            Assert.DoesNotContain(password, output, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task No_password_reaches_the_output_on_a_refusal_either()
    {
        var names = UniqueNames();

        var settings = Settings(names);
        settings["WARDLINE_JURY_PARENT_USERNAME"] = "!!";

        using var factory = new WardlineApiFactory(
            connectionString: fixture.ConnectionString, configurationOverrides: settings);

        var (_, output) = await RunWithAsync(factory, settings);

        foreach (var password in new[] { ProblemPassword, ParentPassword, FriendPassword })
        {
            Assert.DoesNotContain(password, output, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task No_hash_reaches_the_output()
    {
        var names = UniqueNames();

        using var factory = CreateFactory(names);
        var (_, output) = await RunAsync(factory, names);

        await using var context = fixture.CreateContext();
        var hashes = await context.Users
            .Where(row => row.NormalizedUsername != null && row.PasswordHash != null)
            .Select(row => row.PasswordHash!)
            .ToListAsync();

        Assert.All(hashes, hash => Assert.DoesNotContain(hash, output, StringComparison.Ordinal));
    }

    // --- arguments ---------------------------------------------------------------

    [Fact]
    public async Task Other_arguments_are_not_this_command_so_the_app_would_start_normally()
    {
        using var factory = new WardlineApiFactory(connectionString: fixture.ConnectionString);

        Assert.Null(await SeedJuryCommand.RunIfRequestedAsync(
            [], factory.Services, Configuration(factory), new StringWriter()));

        Assert.Null(await SeedJuryCommand.RunIfRequestedAsync(
            ["seed-demo"], factory.Services, Configuration(factory), new StringWriter()));
    }

    // The trap the documented command has to avoid. The image's ENTRYPOINT is
    // already `dotnet WardlineAI.Api.dll`, so `docker compose run backend dotnet
    // WardlineAI.Api.dll seed-jury` arrives here as these three arguments --
    // the command's name is not first, nothing runs, and the web host starts
    // instead. Pinned so the README and .env.production.example keep saying
    // `backend seed-jury`.
    [Fact]
    public async Task The_command_name_has_to_come_first_or_this_is_not_the_command()
    {
        var names = UniqueNames();

        using var factory = CreateFactory(names);

        Assert.Null(await SeedJuryCommand.RunIfRequestedAsync(
            ["dotnet", "WardlineAI.Api.dll", SeedJuryCommand.Name],
            factory.Services,
            Configuration(factory),
            new StringWriter()));

        await using var context = fixture.CreateContext();
        Assert.Equal(0, await context.Users.CountAsync(row => names.All.Contains(row.Username!)));
    }

    [Fact]
    public async Task An_unrecognised_argument_is_refused_with_the_usage()
    {
        var names = UniqueNames();

        using var factory = CreateFactory(names);

        var writer = new StringWriter();
        var exitCode = await SeedJuryCommand.RunIfRequestedAsync(
            ["seed-jury", "--reset"], factory.Services, Configuration(factory), writer);

        Assert.Equal(2, exitCode);
        Assert.Contains("Usage", writer.ToString(), StringComparison.Ordinal);
    }

    // --- running it the way production does --------------------------------------

    // The command as docker-compose would invoke it: a separate process, the
    // published assembly, the values in the environment and nowhere else. This
    // is what proves the documented command works, rather than only the method
    // behind it.
    [Fact]
    public async Task It_runs_as_its_own_process_with_the_values_only_in_the_environment()
    {
        var names = UniqueNames();

        var (exitCode, output) = await RunProcessAsync(names);

        Assert.Equal(0, exitCode);
        Assert.Contains("3 created", output, StringComparison.Ordinal);

        foreach (var password in new[] { ProblemPassword, ParentPassword, FriendPassword })
        {
            Assert.DoesNotContain(password, output, StringComparison.OrdinalIgnoreCase);
        }

        await using var context = fixture.CreateContext();

        foreach (var username in names.All)
        {
            Assert.NotNull(await context.Users.SingleOrDefaultAsync(
                row => row.NormalizedUsername == username.ToLowerInvariant()));
        }
    }

    [Fact]
    public async Task As_its_own_process_with_nothing_set_it_refuses_and_exits_nonzero()
    {
        var (exitCode, output) = await RunProcessAsync(names: null);

        Assert.Equal(1, exitCode);
        Assert.Contains("WARDLINE_JURY_PROBLEM_USERNAME", output, StringComparison.Ordinal);
    }

    // --- helpers -----------------------------------------------------------------

    private sealed record JuryNames(string Problem, string Parent, string Friend)
    {
        public string[] All => [Problem, Parent, Friend];
    }

    private static JuryNames UniqueNames()
    {
        var stem = Guid.NewGuid().ToString("N")[..8];

        return new JuryNames($"jp{stem}", $"jr{stem}", $"jf{stem}");
    }

    private static Dictionary<string, string?> Settings(
        JuryNames names,
        string problemPassword = ProblemPassword,
        string parentPassword = ParentPassword,
        string friendPassword = FriendPassword) =>
        new()
        {
            ["WARDLINE_JURY_PROBLEM_USERNAME"] = names.Problem,
            ["WARDLINE_JURY_PROBLEM_PASSWORD"] = problemPassword,
            ["WARDLINE_JURY_PARENT_USERNAME"] = names.Parent,
            ["WARDLINE_JURY_PARENT_PASSWORD"] = parentPassword,
            ["WARDLINE_JURY_FRIEND_USERNAME"] = names.Friend,
            ["WARDLINE_JURY_FRIEND_PASSWORD"] = friendPassword,
        };

    private WardlineApiFactory CreateFactory(
        JuryNames names,
        string problemPassword = ProblemPassword) =>
        new(
            connectionString: fixture.ConnectionString,
            configurationOverrides: Settings(names, problemPassword));

    private static Task<(int ExitCode, string Output)> RunAsync(
        WardlineApiFactory factory, JuryNames names, string problemPassword = ProblemPassword) =>
        RunWithAsync(factory, Settings(names, problemPassword));

    private static async Task<(int ExitCode, string Output)> RunWithAsync(
        WardlineApiFactory factory, IDictionary<string, string?> settings)
    {
        var writer = new StringWriter();

        var configuration = new ConfigurationBuilder()
            .AddConfiguration(Configuration(factory))
            .AddInMemoryCollection(settings)
            .Build();

        var exitCode = await SeedJuryCommand.RunIfRequestedAsync(
            ["seed-jury"], factory.Services, configuration, writer);

        return (Assert.IsType<int>(exitCode), writer.ToString());
    }

    private static IConfiguration Configuration(WardlineApiFactory factory) =>
        (IConfiguration)factory.Services.GetService(typeof(IConfiguration))!;

    private async Task<(int ExitCode, string Output)> RunProcessAsync(JuryNames? names)
    {
        var assembly = typeof(Program).Assembly.Location;

        var start = new System.Diagnostics.ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Path.GetDirectoryName(assembly)!,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        start.ArgumentList.Add(assembly);
        start.ArgumentList.Add(SeedJuryCommand.Name);

        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        start.Environment["Database__ConnectionString"] = fixture.ConnectionString;
        start.Environment["Database__AutoMigrate"] = "false";
        start.Environment["Jwt__SigningKey"] = "a-test-signing-key-of-at-least-32-characters";
        start.Environment["Encryption__Key"] = "dGVzdC1lbmNyeXB0aW9uLWtleS0zMi1ieXRlcyEhISE=";
        start.Environment["AiService__BaseUrl"] = "http://ai-service.invalid";
        start.Environment["AiService__ApiKey"] = "test-only-ai-service-api-key";

        // Low, so the three hashes do not dominate the test's runtime.
        start.Environment["Accounts__PasswordIterationCount"] = "10000";

        if (names is not null)
        {
            foreach (var (key, value) in Settings(names))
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
