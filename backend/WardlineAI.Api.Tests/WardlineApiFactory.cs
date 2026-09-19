using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

// Boots the real Program pipeline with configuration that satisfies startup
// validation, plus the test-only controllers used to exercise error handling
// and the session authorization policy.
//
// connectionString is supplied only by the tests that need real persistence,
// which point it at a throwaway container. Left null, the deliberately
// unreachable string in appsettings.Test.json stands, so a test that opens a
// connection by accident fails instead of reaching a real database.
//
// aiHandler stands in for the Python AI service. Left null, the deliberately
// unreachable base URL in appsettings.Test.json stands, so a test that calls it
// by accident lands in the "AI service is down" path (see AiServiceClient) for
// diary analysis, risk prediction or emotion classification — scoring, plan
// generation and task adaptation no longer talk to the AI service at all; see
// ScoringService, PlanGeneratorService and TaskAdaptationLogic.
//
// llmHandler stands in for the LLM provider the companion chat calls
// directly (see LlmChatService). Left null, the deliberately unreachable
// base URL in appsettings.Test.json stands, so a test that calls it by
// accident lands in ChatTurnOrchestrator's own LLM-unreachable path.
//
// alertService stands in for TASK-023's Safe Mode inactivity alert. Left
// null, the real LoggingAlertService stands — a test that needs to know an
// alert was actually raised, rather than merely logged, supplies a spy here.
//
// smsSender/emailSender stand in for TASK-025's SOS delivery channels — see
// ISmsSender/IEmailSender for why no real provider is registered by default.
//
// configurationOverrides is the general-purpose escape hatch beneath the
// connectionString-specific one below: any other section a test needs a
// non-default value for (a rate-limiting test wanting a small permit limit
// it can actually exhaust in a few requests, say) without giving that
// section its own named constructor parameter.
public class WardlineApiFactory(
    string environmentName = "Test",
    string? connectionString = null,
    HttpMessageHandler? aiHandler = null,
    HttpMessageHandler? llmHandler = null,
    IAlertService? alertService = null,
    ISmsSender? smsSender = null,
    IEmailSender? emailSender = null,
    IReadOnlyDictionary<string, string?>? configurationOverrides = null)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environmentName);

        // Layered last, and unconditionally: the handful of tests that run under
        // Development or Production to assert environment-specific behaviour must
        // still get test credentials rather than the developer's own settings.
        builder.ConfigureAppConfiguration((context, configuration) =>
            configuration.AddJsonFile(
                Path.Combine(context.HostingEnvironment.ContentRootPath, "appsettings.Test.json"),
                optional: false,
                reloadOnChange: false));

        if (connectionString is not null)
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Database:ConnectionString"] = connectionString,
                }));
        }

        if (configurationOverrides is not null)
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(configurationOverrides));
        }

        builder.ConfigureTestServices(services =>
        {
            services.AddControllers().AddApplicationPart(typeof(ErrorTestController).Assembly);

            if (aiHandler is not null)
            {
                // Replaces only the transport. The typed client, its base
                // address and its timeout are still the ones the application
                // configures, so what is under test is the real client.
                services.AddHttpClient<AiServiceClient>()
                    .ConfigurePrimaryHttpMessageHandler(() => aiHandler);
            }

            if (llmHandler is not null)
            {
                services.AddHttpClient<LlmChatService>()
                    .ConfigurePrimaryHttpMessageHandler(() => llmHandler);
            }

            if (alertService is not null)
            {
                services.AddSingleton(alertService);
            }

            if (smsSender is not null)
            {
                services.AddSingleton(smsSender);
            }

            if (emailSender is not null)
            {
                services.AddSingleton(emailSender);
            }
        });
    }
}
