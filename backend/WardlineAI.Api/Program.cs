using System.Text.Json;
using Scalar.AspNetCore;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Extensions;
using WardlineAI.Api.Hubs;

var builder = WebApplication.CreateBuilder(args);

// The floor beneath RequestBodySizeLimitMiddleware: that middleware reads
// Content-Length, which a chunked request (no declared length) never sets,
// so it passes the middleware unchecked. Kestrel's own limit is what a
// chunked body is actually measured against, mid-stream, as it is read —
// see the middleware's own comment for how the two paths differ in the
// response they produce.
builder.WebHost.ConfigureKestrel(serverOptions =>
{
    serverOptions.Limits.MaxRequestBodySize = RequestLimits.MaxBodyBytes;
});

builder.Services.AddWardlineOptions(builder.Configuration, builder.Environment);
builder.Services.AddWardlineDatabase();
builder.Services.AddWardlineErrorHandling();
builder.Services.AddWardlineAuthentication();
builder.Services.AddAiServiceClient();
builder.Services.AddLlmChatClient();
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

// Both minimal-API and SignalR JSON default to camel case already, but
// pinning it explicitly here is what every DTO's now-absent
// [JsonPropertyName] attribute used to guarantee individually — see the
// removal pass this line covers. MVC's own JsonOptions (used by every
// [ApiController] response) already defaults to camel case out of the box
// and needs no equivalent call here.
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

// Outermost, so the log line records the status the client actually sees.
app.UseWardlineRequestLogging();
app.UseExceptionHandler();

// After the exception handler, not before: this throws PayloadTooLargeException
// for an oversized body, and only code running "inside" UseExceptionHandler
// has that exception caught and shaped — see RequestBodySizeLimitMiddleware.
app.UseWardlineRequestBodySizeLimit();
app.UseWardlineStatusCodeResponses();

// Below the status-code middleware, so the empty 401 the bearer handler
// produces for a missing, expired or malformed token comes back in the
// standard {"error":{...}} shape rather than with no body.
app.UseAuthentication();
app.UseAuthorization();

// After authorization: partitioning a rate limit by token (see
// AddWardlineRateLimiting) needs HttpContext.User already populated.
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapControllers();
app.MapHub<ChatHub>("/hubs/chat");

// Before the first request rather than on it: the schema is a precondition for
// serving, not something to discover halfway through a session handshake.
await app.MigrateWardlineDatabaseAsync();

app.Run();

public partial class Program;
