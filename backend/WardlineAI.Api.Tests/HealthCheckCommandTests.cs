using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using WardlineAI.Api.Extensions;

namespace WardlineAI.Api.Tests;

public class HealthCheckCommandTests
{
    [Theory]
    [InlineData("")]
    [InlineData("--other")]
    [InlineData("--healthcheck")]
    [InlineData("--healthcheck|http://a|extra")]
    public async Task Other_arguments_start_the_app_normally(string args)
    {
        Assert.Null(await HealthCheckCommand.RunIfRequestedAsync(args.Split('|', StringSplitOptions.RemoveEmptyEntries)));
    }

    [Fact]
    public async Task A_healthy_instance_exits_zero()
    {
        await using var app = await StartAsync(healthy: true);

        Assert.Equal(0, await HealthCheckCommand.RunIfRequestedAsync(["--healthcheck", HealthUrl(app)]));
    }

    [Fact]
    public async Task An_unhealthy_instance_exits_one()
    {
        await using var app = await StartAsync(healthy: false);

        Assert.Equal(1, await HealthCheckCommand.RunIfRequestedAsync(["--healthcheck", HealthUrl(app)]));
    }

    [Fact]
    public async Task Nothing_listening_exits_one()
    {
        Assert.Equal(1, await HealthCheckCommand.RunIfRequestedAsync(["--healthcheck", "http://127.0.0.1:1/health"]));
    }

    [Fact]
    public async Task A_malformed_url_exits_one()
    {
        Assert.Equal(1, await HealthCheckCommand.RunIfRequestedAsync(["--healthcheck", "not a url"]));
    }

    private static async Task<WebApplication> StartAsync(bool healthy)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        var app = builder.Build();
        app.MapGet("/health", () => healthy ? Results.Ok(new { status = "ok" }) : Results.StatusCode(503));

        await app.StartAsync();

        return app;
    }

    private static string HealthUrl(WebApplication app) =>
        app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single() + "/health";
}
