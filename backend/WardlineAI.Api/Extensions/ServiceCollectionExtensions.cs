using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;
using WardlineAI.Api.Errors;
using WardlineAI.Api.Services.Chat;
using WardlineAI.Api.Services.Diary;
using WardlineAI.Api.Services.Progress;
using WardlineAI.Api.Services.RiskPrediction;

namespace WardlineAI.Api.Extensions;

public static class ServiceCollectionExtensions
{
    // Binds and validates every configuration section. Validation runs at
    // startup so misconfiguration fails fast rather than on first request.
    public static IServiceCollection AddWardlineOptions(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<AiServiceOptions>()
            .Bind(configuration.GetSection(AiServiceOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<LlmChatOptions>()
            .Bind(configuration.GetSection(LlmChatOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<AdaptationOptions>()
            .Bind(configuration.GetSection(AdaptationOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<DiaryInsightsOptions>()
            .Bind(configuration.GetSection(DiaryInsightsOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<ProgressOptions>()
            .Bind(configuration.GetSection(ProgressOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<ChallengeOptions>()
            .Bind(configuration.GetSection(ChallengeOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<RiskPredictionOptions>()
            .Bind(configuration.GetSection(RiskPredictionOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<EncryptionOptions>()
            .Bind(configuration.GetSection(EncryptionOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<SafeModeOptions>()
            .Bind(configuration.GetSection(SafeModeOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<SosNotificationOptions>()
            .Bind(configuration.GetSection(SosNotificationOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<RateLimitingOptions>()
            .Bind(configuration.GetSection(RateLimitingOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<AppOptions>()
            .Bind(configuration.GetSection(AppOptions.SectionName))
            .PostConfigure(options =>
            {
                if (string.IsNullOrWhiteSpace(options.EnvironmentName))
                {
                    options.EnvironmentName = environment.EnvironmentName;
                }
            })
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services;
    }

    public static IServiceCollection AddWardlineDatabase(this IServiceCollection services)
    {
        services.AddDbContext<WardlineDbContext>((provider, options) =>
        {
            var databaseOptions = provider.GetRequiredService<IOptions<DatabaseOptions>>().Value;

            options
                .UseNpgsql(databaseOptions.ConnectionString)
                .UseSnakeCaseNamingConvention();
        });

        return services;
    }

    // Anonymous bearer authentication. The signing key comes from the Jwt
    // configuration section — validated at startup, never hardcoded — and a
    // token carries nothing but the user's GUID and its validity window.
    public static IServiceCollection AddWardlineAuthentication(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<SessionTokenService>();
        services.AddScoped<ICurrentUser, CurrentUser>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        // Bound here rather than inline above so the options come from the same
        // validated JwtOptions instance the token service issues with.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                var options = jwt.Value;

                // Keep `sub` as `sub` instead of remapping it to the legacy
                // ClaimTypes URIs; ClaimsPrincipalExtensions reads it by name.
                bearer.MapInboundClaims = false;

                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = options.Issuer,
                    ValidateAudience = true,
                    ValidAudience = options.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = SessionTokenService.SigningKey(options),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(options.ClockSkewSeconds),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = JwtRegisteredClaimNames.Sub,
                };

                // A rejected token is the client's problem, not a server fault:
                // the handler already answers 401, and UseStatusCodePages gives
                // that response the standard error body. Suppressing the
                // exception detail keeps validation failures out of the
                // WWW-Authenticate header too.
                bearer.IncludeErrorDetails = false;

                // SignalR cannot always put a bearer token in an Authorization
                // header — the browser transports it would otherwise need
                // (Server-Sent Events, long polling) cannot set custom headers
                // on the request that starts them. This is the standard,
                // documented fix: a hub connection may carry its token on the
                // query string instead, and it is accepted only for hub
                // requests, so nothing else about how a token is presented
                // changes.
                bearer.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];

                        if (!StringValues.IsNullOrEmpty(accessToken)
                            && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    },

                    // TASK-031: a token's signature, issuer and lifetime being
                    // valid is not the same question as "does this account
                    // still exist" — DELETE /profile soft-deletes a row this
                    // self-contained token has no way to know about on its
                    // own. This is the one place that check has to live: it
                    // runs for every request on this scheme, controllers and
                    // the /hubs/chat SignalR connection alike, so no future
                    // endpoint can forget it the way a per-controller check
                    // could be forgotten.
                    //
                    // A real database read on every authenticated request —
                    // the one deliberate exception to this pipeline being
                    // otherwise fully stateless (see AuthenticationTests'
                    // own comment on that). The trade is direct: without it,
                    // "delete my data" would be a promise the token itself
                    // could keep ignoring until it expired on its own.
                    OnTokenValidated = async context =>
                    {
                        var userId = context.Principal?.FindUserId();

                        if (userId is null)
                        {
                            context.Fail("The token's subject is missing or malformed.");
                            return;
                        }

                        var database = context.HttpContext.RequestServices
                            .GetRequiredService<WardlineDbContext>();

                        var isLive = await database.Users
                            .AsNoTracking()
                            .AnyAsync(
                                user => user.Id == userId && user.DeletedAt == null,
                                context.HttpContext.RequestAborted);

                        if (!isLive)
                        {
                            context.Fail("This session no longer exists.");
                        }
                    },
                };
            });

        services.AddAuthorizationBuilder()
            .SetDefaultPolicy(SessionPolicy())
            .AddPolicy(AuthorizationPolicies.AnonymousSession, SessionPolicy());

        return services;
    }

    private static AuthorizationPolicy SessionPolicy() =>
        new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .RequireAssertion(context => context.User.FindUserId() is not null)
            .Build();

    public static IServiceCollection AddWardlineErrorHandling(this IServiceCollection services)
    {
        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();

        // Model-validation failures use the same shape as everything else.
        // PostConfigure so this wins regardless of when AddControllers() runs.
        services.PostConfigure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                var message = string.Join(
                    " ",
                    context.ModelState.Values
                        .SelectMany(entry => entry.Errors)
                        .Select(error => error.ErrorMessage)
                        .Where(text => !string.IsNullOrWhiteSpace(text)));

                if (string.IsNullOrWhiteSpace(message))
                {
                    message = "The request was invalid.";
                }

                return new ObjectResult(ApiError.Create(ErrorCodes.Validation, message))
                {
                    StatusCode = StatusCodes.Status400BadRequest,
                };
            };
        });

        return services;
    }

    // Daily task adaptation: the service that grows a plan, and the job that
    // runs it at night.
    //
    // The service is scoped because it holds a DbContext; the job is a
    // singleton BackgroundService that opens its own scope per sweep. Both are
    // registered even when the nightly run is switched off — the job checks
    // Enabled and returns, and the on-demand trigger on the plans controller
    // keeps working, so adaptation stays exercisable in an environment where a
    // background timer would be a nuisance.
    public static IServiceCollection AddWardlineTaskAdaptation(this IServiceCollection services)
    {
        services.AddScoped<TaskAdaptationService>();

        // Registered as itself as well as a hosted service, so a test can drive
        // RunOnceAsync directly rather than waiting for the configured hour.
        services.AddSingleton<DailyTaskAdaptationJob>();
        services.AddHostedService(provider => provider.GetRequiredService<DailyTaskAdaptationJob>());

        return services;
    }

    // Diary pattern analysis: the service that reads a diary and stores what the
    // AI service made of it, the queue that keeps that off the save path, the
    // worker that drains the queue, and the nightly sweep for people who have
    // stopped writing.
    //
    // The service is scoped because it holds a DbContext. The queue is a
    // singleton because a controller writes to it and a background worker reads
    // from it — one channel, for the life of the process. Both background
    // services are registered even when Enabled is off; each checks it and
    // returns, so the wiring is the same in every environment and only the
    // behaviour differs.
    public static IServiceCollection AddWardlineDiaryInsights(this IServiceCollection services)
    {
        services.AddScoped<DiaryInsightsService>();
        services.AddSingleton<DiaryInsightsQueue>();
        services.AddHostedService<DiaryInsightsWorker>();

        // Registered as itself as well as a hosted service, so a test can drive
        // RunOnceAsync directly rather than waiting for the configured hour —
        // the same arrangement DailyTaskAdaptationJob uses.
        services.AddSingleton<DailyDiaryInsightsJob>();
        services.AddHostedService(provider => provider.GetRequiredService<DailyDiaryInsightsJob>());

        return services;
    }

    // The nightly progress rollup: the service that turns one day's diary and
    // task completions into one snapshot per user, and the job that runs it.
    //
    // The service is scoped because it holds a DbContext; the job is a
    // singleton BackgroundService that opens its own scope per sweep — the same
    // arrangement as task adaptation and diary insights, and registered even
    // when Enabled is off so a test can still drive RunOnceAsync directly.
    public static IServiceCollection AddWardlineProgress(this IServiceCollection services)
    {
        services.AddScoped<ProgressRollupService>();

        services.AddSingleton<DailyProgressRollupJob>();
        services.AddHostedService(provider => provider.GetRequiredService<DailyProgressRollupJob>());

        return services;
    }

    // Cross-signal risk prediction (TASK-021): the service that gathers a
    // person's diary, chat and task history and stores what the AI service
    // forecasts from them, and the nightly job that runs it.
    //
    // The service is scoped because it holds a DbContext; the job is a
    // singleton BackgroundService that opens its own scope per sweep — the
    // same arrangement as diary insights and progress. Unlike diary insights
    // there is no queue and no worker: this feature has only the nightly
    // sweep, by design — see RiskPredictionService's own comment for why.
    public static IServiceCollection AddWardlineRiskPrediction(this IServiceCollection services)
    {
        services.AddScoped<RiskPredictionService>();

        services.AddSingleton<DailyRiskPredictionJob>();
        services.AddHostedService(provider => provider.GetRequiredService<DailyRiskPredictionJob>());

        return services;
    }

    // The 24/7 companion chat: the service ChatHub uses for persistence, and
    // the orchestrator that runs one turn against the LLM provider — see
    // ChatTurnOrchestrator. Both scoped, the same as every other feature
    // service here; the hub itself carries no state of its own.
    public static IServiceCollection AddWardlineChat(this IServiceCollection services)
    {
        services.AddScoped<ChatService>();
        services.AddScoped<ChatTurnOrchestrator>();

        return services;
    }

    // Field-level encryption (TASK-030): see IEncryptionService for what this
    // registration is expected to grow into — a rotation-aware
    // implementation, still behind the same interface — once that job exists.
    public static IServiceCollection AddWardlineEncryption(this IServiceCollection services)
    {
        services.AddSingleton<IEncryptionService, AesGcmEncryptionService>();

        return services;
    }

    // Safe Mode (TASK-023): the sweep that watches for inactivity, and
    // SafeModeAlertService, which delivers through the same tracked SMS/email
    // path AddWardlineSosNotifications registers below (order between the two
    // calls does not matter — both are registered before the host builds).
    // Same arrangement as the other nightly jobs otherwise — a scoped service
    // holding the DbContext, a singleton BackgroundService opening its own
    // scope per sweep — except this one polls every few minutes rather than
    // once a night, since an inactivity breach is time sensitive in a way a
    // plan adaptation is not.
    public static IServiceCollection AddWardlineSafety(this IServiceCollection services)
    {
        services.AddScoped<IAlertService, SafeModeAlertService>();

        services.AddScoped<SafeModeInactivityService>();
        services.AddSingleton<SafeModeInactivityCheckJob>();
        services.AddHostedService(provider => provider.GetRequiredService<SafeModeInactivityCheckJob>());

        return services;
    }

    // Points and badges (TASK-026): a scoped service with no background job of
    // its own, since evaluating a count against a jsonb condition is a local
    // query, not a network call — unlike diary insights or SOS notification,
    // there is nothing here worth taking off the request path.
    public static IServiceCollection AddWardlineGamification(this IServiceCollection services)
    {
        services.AddScoped<GamificationService>();

        return services;
    }

    // Missions and daily challenges (TASK-027): a scoped assignment service
    // and completion service, and the nightly job that pre-assigns
    // tomorrow's set — registered even when Enabled is off, since
    // ChallengeAssignmentService.EnsureAssignedAsync assigns on demand from
    // the read path regardless, the same "background job is an optimisation,
    // not a dependency" arrangement task adaptation's on-demand trigger uses.
    public static IServiceCollection AddWardlineChallenges(this IServiceCollection services)
    {
        services.AddScoped<ChallengeAssignmentService>();
        services.AddScoped<ChallengeCompletionService>();

        services.AddSingleton<DailyChallengeAssignmentJob>();
        services.AddHostedService(provider => provider.GetRequiredService<DailyChallengeAssignmentJob>());

        return services;
    }

    // SOS notification delivery (TASK-025): the queue that keeps sending off
    // the SOS request path, the worker that drains it, and the senders it
    // sends through — see ISmsSender/IEmailSender for why the only
    // registered implementations today log rather than deliver.
    public static IServiceCollection AddWardlineSosNotifications(this IServiceCollection services)
    {
        services.AddSingleton<ISmsSender, LoggingSmsSender>();
        services.AddSingleton<IEmailSender, LoggingEmailSender>();

        services.AddScoped<SosNotificationService>();
        services.AddSingleton<SosNotificationQueue>();
        services.AddHostedService<SosNotificationWorker>();

        return services;
    }

    // Per-token rate limiting (TASK-032): a generous default applied to
    // every request, and a separate, even more generous "sos" policy for
    // POST /sos-events — see RateLimitingOptions for the tuning and why SOS
    // gets its own. Chat's own per-message limiter (ChatRateLimiter) is
    // registered here too, even though it never goes through
    // AddRateLimiter/UseRateLimiter: SignalR hub method calls do not pass
    // through the HTTP rate-limiting middleware the way a controller action
    // does, so it is checked explicitly by ChatHub instead — see that
    // class's own comment.
    //
    // Reads RateLimitingOptions through the request's own RequestServices
    // inside each partition factory below, rather than capturing one value
    // read from IConfiguration when this method runs. AddRateLimiter's
    // configuration action executes during service registration, before the
    // container is built — anything bound from IConfiguration directly here
    // would freeze in whatever the configuration happened to be at that
    // instant, which is a real difference in tests: WardlineApiFactory
    // layers its configurationOverrides on afterwards. Resolving IOptions
    // per-request is what makes those overrides actually take effect, the
    // same way every other feature's options already do.
    public static IServiceCollection AddWardlineRateLimiting(this IServiceCollection services)
    {
        services.AddSingleton<ChatRateLimiter>();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Never a bare 429 with no context, and never alarming — most of
            // all on the surfaces named here. This is throttling of
            // automated abuse, not a system failure, and the wording says so
            // plainly rather than reading like an error the person did
            // something wrong to cause.
            options.OnRejected = async (context, cancellationToken) =>
            {
                var isSafetyCritical = context.HttpContext.Request.Path
                    .StartsWithSegments("/sos-events", StringComparison.OrdinalIgnoreCase);

                var message = isSafetyCritical
                    ? "Получаваме много заявки от това устройство в момента. "
                      + "Ако имаш нужда от спешна помощ, ресурсите за помощ по-долу остават достъпни."
                    : "Твърде много заявки за кратко време. Изчакай малко и опитай отново.";

                context.HttpContext.Response.ContentType = "application/json";

                await context.HttpContext.Response.WriteAsJsonAsync(
                    ApiError.Create(ErrorCodes.RateLimited, message), cancellationToken);
            };

            // Per token, never per IP — see AddWardlineAuthentication and
            // FindUserId. Mobile IPs are unreliable and shared IPs would
            // throttle unrelated users together; the token is what actually
            // identifies one caller. The one route with no token yet —
            // POST /session, which is how a token is first obtained — falls
            // back to the connection's IP, since there is nothing else to
            // key it on.
            static string PartitionKey(HttpContext httpContext) =>
                httpContext.User.FindUserId()?.ToString()
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "unknown";

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            {
                var rateLimiting = RateLimitingOptionsFor(httpContext);

                return RateLimitPartition.GetSlidingWindowLimiter(
                    PartitionKey(httpContext),
                    _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = rateLimiting.DefaultPermitLimit,
                        Window = TimeSpan.FromSeconds(rateLimiting.DefaultWindowSeconds),
                        SegmentsPerWindow = 4,
                        QueueLimit = rateLimiting.QueueLimit,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    });
            });

            // Composes with, rather than replaces, the global limiter above —
            // both must grant a lease. In practice this policy's own, much
            // tighter window is what actually governs POST /sos-events; the
            // global one is a distant backstop.
            options.AddPolicy("sos", httpContext =>
            {
                var rateLimiting = RateLimitingOptionsFor(httpContext);

                return RateLimitPartition.GetSlidingWindowLimiter(
                    PartitionKey(httpContext),
                    _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = rateLimiting.SosPermitLimit,
                        Window = TimeSpan.FromSeconds(rateLimiting.SosWindowSeconds),
                        SegmentsPerWindow = 4,
                        QueueLimit = 0,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    });
            });
        });

        return services;
    }

    private static RateLimitingOptions RateLimitingOptionsFor(HttpContext httpContext) =>
        httpContext.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;

    public static IServiceCollection AddAiServiceClient(this IServiceCollection services)
    {
        services.AddHttpClient<AiServiceClient>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<AiServiceOptions>>().Value;

            client.BaseAddress = new Uri(options.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        });

        return services;
    }

    // The LLM provider the companion chat (TASK-018/020) calls directly —
    // see LlmChatService. The API key is set on the client's own default
    // headers exactly once, here, and nowhere in this codebase reads it back
    // out to log it.
    public static IServiceCollection AddLlmChatClient(this IServiceCollection services)
    {
        services.AddHttpClient<LlmChatService>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<LlmChatOptions>>().Value;

            client.BaseAddress = new Uri(options.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            client.DefaultRequestHeaders.Add("x-api-key", options.ApiKey);
            client.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");
        });

        return services;
    }

    // Risk-assessment scoring (TASK-011, ported from the Python AI service).
    // Stateless and dependency-free — no DbContext, no HttpClient — so scoped
    // registration is purely for consistency with every other feature service
    // registered in this file rather than anything ScoringService itself needs.
    public static IServiceCollection AddWardlineRiskScoring(this IServiceCollection services)
    {
        services.AddScoped<ScoringService>();

        return services;
    }

    // Initial action-plan generation (TASK-012, ported from the Python AI
    // service). Stateless and dependency-free, the same reasoning as
    // AddWardlineRiskScoring just above.
    public static IServiceCollection AddWardlinePlanGeneration(this IServiceCollection services)
    {
        services.AddScoped<PlanGeneratorService>();

        return services;
    }
}
