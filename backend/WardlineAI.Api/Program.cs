using System.Text.Json;
using Scalar.AspNetCore;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Extensions;
using WardlineAI.Api.Hubs;

if (await HealthCheckCommand.RunIfRequestedAsync(args) is { } healthCheckExitCode)
{
    return healthCheckExitCode;
}

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(serverOptions =>
{
    serverOptions.Limits.MaxRequestBodySize = RequestLimits.MaxBodyBytes;
});

builder.Services.AddWardlineOptions(builder.Configuration, builder.Environment);
builder.Services.AddWardlineDatabase();
builder.Services.AddWardlineErrorHandling();
builder.Services.AddWardlineAuthentication();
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

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapControllers();
app.MapHub<ChatHub>("/hubs/chat");

await app.MigrateWardlineDatabaseAsync();

app.Run();

return 0;

public partial class Program;
