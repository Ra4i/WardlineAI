using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace WardlineAI.Api.Tests;

// Boots the real Program pipeline with configuration that satisfies startup
// validation, plus the test-only controller used to exercise error handling.
// No database connection is opened: none of these tests touch EF Core.
public class WardlineApiFactory(string environmentName = "Development") : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environmentName);

        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:ConnectionString"] = "Host=localhost;Database=unused;Username=unused;Password=unused",
                ["AiService:BaseUrl"] = "http://ai-service.invalid",
                ["AiService:TimeoutSeconds"] = "15",
                ["Jwt:SigningKey"] = "test-signing-key-with-at-least-32-chars",
            }));

        builder.ConfigureTestServices(services =>
            services.AddControllers().AddApplicationPart(typeof(ErrorTestController).Assembly));
    }
}
