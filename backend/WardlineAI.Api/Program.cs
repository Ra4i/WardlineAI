using Scalar.AspNetCore;
using WardlineAI.Api.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddWardlineOptions(builder.Configuration, builder.Environment);
builder.Services.AddWardlineDatabase();
builder.Services.AddWardlineErrorHandling();
builder.Services.AddWardlineAuthentication();
builder.Services.AddAiServiceClient();
builder.Services.AddWardlineTaskAdaptation();
builder.Services.AddWardlineDiaryInsights();
builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

// Outermost, so the log line records the status the client actually sees.
app.UseWardlineRequestLogging();
app.UseExceptionHandler();
app.UseWardlineStatusCodeResponses();

// Below the status-code middleware, so the empty 401 the bearer handler
// produces for a missing, expired or malformed token comes back in the
// standard {"error":{...}} shape rather than with no body.
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapControllers();

// Before the first request rather than on it: the schema is a precondition for
// serving, not something to discover halfway through a session handshake.
await app.MigrateWardlineDatabaseAsync();

app.Run();

public partial class Program;
