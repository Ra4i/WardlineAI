using System.Text.Json;
using Microsoft.AspNetCore.HttpOverrides;
using Scalar.AspNetCore;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Extensions;
using WardlineAI.Api.Hubs;

if (await HealthCheckCommand.RunIfRequestedAsync(args) is { } healthCheckExitCode)
{
    return healthCheckExitCode;
}

var builder = WebApplication.CreateBuilder(args);

// A host that assigns the port through PORT (Render does) wins over the
// default; without PORT nothing changes.
if (ListenPort.UrlFor(Environment.GetEnvironmentVariable("PORT")) is { } listenUrl)
{
    builder.WebHost.UseUrls(listenUrl);
}

builder.WebHost.ConfigureKestrel(serverOptions =>
{
    serverOptions.Limits.MaxRequestBodySize = RequestLimits.MaxBodyBytes;
});

// Behind a reverse proxy every request arrives from the proxy's address, so
// per-IP rate limits would share one bucket. Off unless ForwardedHeaders:Enabled
// is true. The flag is read late (here and after Build) so that it sees the
// final configuration, test overrides included.
builder.Services.AddOptions<ForwardedHeadersOptions>()
    .Configure<IConfiguration>((options, configuration) =>
    {
        if (!configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
        {
            return;
        }

        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

        // Trade-off: a PaaS does not tell us its proxy's address, so the
        // known-proxy and known-network lists are cleared and the headers are
        // trusted from any sender. That is only safe while the app can be
        // reached solely through the proxy. If a client can connect directly,
        // it can send its own X-Forwarded-For and pick its own rate-limit
        // bucket. With the default ForwardLimit of 1, only the right-most
        // X-Forwarded-For entry (the one the nearest proxy appended) is used.
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
    });

builder.Services.AddWardlineOptions(builder.Configuration, builder.Environment);
builder.Services.AddWardlineDatabase();
builder.Services.AddWardlineErrorHandling();
builder.Services.AddWardlineAuthentication();
builder.Services.AddWardlineAccounts();
builder.Services.AddAiServiceClient();
builder.Services.AddWardlineRiskScoring();
builder.Services.AddWardlinePlanGeneration();
builder.Services.AddWardlineTaskAdaptation();
builder.Services.AddWardlineDiaryInsights();
builder.Services.AddWardlineRiskPrediction();
builder.Services.AddWardlineProgress();
builder.Services.AddWardlineChat();
builder.Services.AddWardlineEncryption();
builder.Services.AddWardlineSafety();
builder.Services.AddWardlineGamification();
builder.Services.AddWardlineChallenges();
builder.Services.AddWardlineSosNotifications();
builder.Services.AddWardlineRateLimiting();
builder.Services.AddWardlineDemoSeeding();
builder.Services.AddWardlineEducation();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
});

builder.Services.AddSignalR()
    .AddJsonProtocol(options =>
    {
        options.PayloadSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    });

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

// A one-off command: handled before the web host starts, then the process exits.
if (await SeedDemoCommand.RunIfRequestedAsync(args, app.Services, app.Configuration, Console.Out) is { } seedExitCode)
{
    return seedExitCode;
}

// The same, for the three competition test accounts. Like seed-demo it runs
// before the migration step below, so it checks the schema itself rather than
// applying one.
if (await SeedJuryCommand.RunIfRequestedAsync(args, app.Services, app.Configuration, Console.Out) is { } juryExitCode)
{
    return juryExitCode;
}

// And the one administrator, who can manage education content from /admin.
// Also before the migration step, and it checks the schema itself too.
if (await SeedAdminCommand.RunIfRequestedAsync(args, app.Services, app.Configuration, Console.Out)
    is { } adminExitCode)
{
    return adminExitCode;
}

// First, so everything after it (logging, rate limiting) sees the real client.
if (app.Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
{
    app.UseForwardedHeaders();
}

app.UseWardlineRequestLogging();
app.UseExceptionHandler();

app.UseWardlineRequestBodySizeLimit();
app.UseWardlineStatusCodeResponses();

app.UseAuthentication();
app.UseAuthorization();

app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Before the endpoints, and scoped to /admin only: the static admin page with
// its own Content-Security-Policy. After UseAuthentication/UseAuthorization so
// the branch sits in the normal pipeline, but the page itself is anonymous --
// it is the /admin/education API behind it that requires the role.
app.UseWardlineAdminPage();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapControllers();
app.MapHub<ChatHub>("/hubs/chat");

await app.MigrateWardlineDatabaseAsync();

// After the schema, before the first request: chat content written before it
// was encrypted is moved into the encrypted columns. Idempotent, so a restart
// with nothing left to do costs one query per table.
await app.EncryptExistingChatContentAsync();

app.Run();

return 0;

public partial class Program;
