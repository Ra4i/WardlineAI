using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

public class WardlineApiFactory(
    string environmentName = "Test",
    string? connectionString = null,
    HttpMessageHandler? aiHandler = null,
    IReadOnlyDictionary<string, string?>? configurationOverrides = null,
    TimeProvider? timeProvider = null)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environmentName);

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
                services.AddHttpClient<AiServiceClient>()
                    .ConfigurePrimaryHttpMessageHandler(() => aiHandler);

                services.AddHttpClient<AiChatClient>()
                    .ConfigurePrimaryHttpMessageHandler(() => aiHandler);
            }

            // Registered after the app's own TryAddSingleton(TimeProvider.System),
            // so this is the instance everything resolves. Lets a test drive a
            // window (an account lockout, say) instead of waiting one out.
            if (timeProvider is not null)
            {
                services.AddSingleton(timeProvider);
            }
        });
    }
}
