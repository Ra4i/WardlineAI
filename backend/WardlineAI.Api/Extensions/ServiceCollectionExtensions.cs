using System.Net.Http.Headers;
using System.Threading.RateLimiting;
using WardlineAI.Api.Services.Accounts;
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
using WardlineAI.Api.Entities;
using WardlineAI.Api.Errors;
using WardlineAI.Api.Services.Chat;
using WardlineAI.Api.Services.Demo;
using WardlineAI.Api.Services.Diary;
using WardlineAI.Api.Services.Progress;
using WardlineAI.Api.Services.RiskPrediction;

namespace WardlineAI.Api.Extensions;

public static class ServiceCollectionExtensions
{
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

        services.AddOptions<AccountOptions>()
            .Bind(configuration.GetSection(AccountOptions.SectionName))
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

        // No ApiKey is valid: it keeps the logging email stub (AddWardlineSosNotifications).
        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<RateLimitingOptions>()
            .Bind(configuration.GetSection(RateLimitingOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<ChatOptions>()
            .Bind(configuration.GetSection(ChatOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                chat => chat.MaxPromptMessages >= chat.HistoryWindow,
                "Chat:MaxPromptMessages must be at least Chat:HistoryWindow.")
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
                .UseNpgsql(PostgresConnectionString.ToNpgsql(databaseOptions.ConnectionString))
                .UseSnakeCaseNamingConvention();
        });

        return services;
    }

    public static IServiceCollection AddWardlineAuthentication(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<SessionTokenService>();
        services.AddScoped<ICurrentUser, CurrentUser>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                var options = jwt.Value;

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

                    // MapInboundClaims is off, so a claim keeps the name it was
                    // issued with. Point the role lookup at that short name
                    // rather than the WS-* URI, so RequireRole matches what
                    // SessionTokenService writes.
                    RoleClaimType = UserRoles.ClaimType,
                };

                bearer.IncludeErrorDetails = false;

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
            .AddPolicy(AuthorizationPolicies.AnonymousSession, SessionPolicy())
            .AddPolicy(AuthorizationPolicies.AdminOnly, AdminPolicy());

        return services;
    }

    private static AuthorizationPolicy SessionPolicy() =>
        new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .RequireAssertion(context => context.User.FindUserId() is not null)
            .Build();

    // Everything the session policy asks for, plus the role claim. A missing
    // claim is a 403 rather than a 401, because the caller did authenticate --
    // they are simply not an admin.
    private static AuthorizationPolicy AdminPolicy() =>
        new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .RequireAssertion(context => context.User.FindUserId() is not null)
            .RequireRole(UserRoles.Admin)
            .Build();

    public static IServiceCollection AddWardlineErrorHandling(this IServiceCollection services)
    {
        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();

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

    public static IServiceCollection AddWardlineTaskAdaptation(this IServiceCollection services)
    {
        services.AddScoped<TaskAdaptationService>();

        services.AddSingleton<DailyTaskAdaptationJob>();
        services.AddHostedService(provider => provider.GetRequiredService<DailyTaskAdaptationJob>());

        return services;
    }

    public static IServiceCollection AddWardlineDiaryInsights(this IServiceCollection services)
    {
        services.AddScoped<DiaryInsightsService>();
        services.AddSingleton<DiaryInsightsQueue>();
        services.AddHostedService<DiaryInsightsWorker>();

        services.AddSingleton<DailyDiaryInsightsJob>();
        services.AddHostedService(provider => provider.GetRequiredService<DailyDiaryInsightsJob>());

        return services;
    }

    public static IServiceCollection AddWardlineProgress(this IServiceCollection services)
    {
        services.AddScoped<ProgressRollupService>();

        services.AddSingleton<DailyProgressRollupJob>();
        services.AddHostedService(provider => provider.GetRequiredService<DailyProgressRollupJob>());

        return services;
    }

    public static IServiceCollection AddWardlineRiskPrediction(this IServiceCollection services)
    {
        services.AddScoped<RiskPredictionService>();

        services.AddSingleton<DailyRiskPredictionJob>();
        services.AddHostedService(provider => provider.GetRequiredService<DailyRiskPredictionJob>());

        return services;
    }

    public static IServiceCollection AddWardlineChat(this IServiceCollection services)
    {
        services.AddSingleton<ResponseBankRepository>();
        services.AddSingleton<ResponseVariantTracker>();
        services.AddSingleton<DialogueEngineService>();

        services.AddScoped<ChatService>();
        services.AddScoped<ChatTurnOrchestrator>();
        services.AddScoped<UserContextBuilder>();

        services.AddScoped<ConversationSummaryService>();
        services.AddSingleton<ConversationSummaryAttempts>();
        services.AddSingleton<SoftCheckInCooldown>();
        services.AddScoped<ChatContentBackfill>();
        services.AddSingleton<ConversationSummaryQueue>();
        services.AddHostedService<ConversationSummaryWorker>();

        // Same AI service, same key, but no HttpClient timeout: a streamed
        // reply outlives any fixed request timeout, so AiChatClient enforces
        // its own first-token and idle deadlines (ChatOptions).
        services.AddHttpClient<AiChatClient>((provider, client) =>
        {
            var aiService = provider.GetRequiredService<IOptions<AiServiceOptions>>().Value;

            client.BaseAddress = new Uri(aiService.BaseUrl);
            client.Timeout = Timeout.InfiniteTimeSpan;
            client.DefaultRequestHeaders.Add(AiServiceClient.ApiKeyHeader, aiService.ApiKey);
        });

        return services;
    }

    public static IServiceCollection AddWardlineEncryption(this IServiceCollection services)
    {
        services.AddSingleton<IEncryptionService, AesGcmEncryptionService>();

        return services;
    }

    public static IServiceCollection AddWardlineSafety(this IServiceCollection services)
    {
        services.AddScoped<IAlertService, SafeModeAlertService>();

        services.AddScoped<SafeModeInactivityService>();
        services.AddSingleton<SafeModeInactivityCheckJob>();
        services.AddHostedService(provider => provider.GetRequiredService<SafeModeInactivityCheckJob>());

        return services;
    }

    // Not reachable from any route: only the seed-demo command resolves it.
    public static IServiceCollection AddWardlineDemoSeeding(this IServiceCollection services)
    {
        services.AddScoped<DemoDataSeeder>();

        return services;
    }

    public static IServiceCollection AddWardlineEducation(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<SubstanceContentSeeder>();

        return services;
    }

    public static IServiceCollection AddWardlineGamification(this IServiceCollection services)
    {
        services.AddScoped<GamificationService>();

        return services;
    }

    public static IServiceCollection AddWardlineChallenges(this IServiceCollection services)
    {
        services.AddScoped<ChallengeAssignmentService>();
        services.AddScoped<ChallengeCompletionService>();

        services.AddSingleton<DailyChallengeAssignmentJob>();
        services.AddHostedService(provider => provider.GetRequiredService<DailyChallengeAssignmentJob>());

        return services;
    }

    public static IServiceCollection AddWardlineSosNotifications(this IServiceCollection services)
    {
        services.AddSingleton<ISmsSender, LoggingSmsSender>();

        services.AddHttpClient<HttpEmailSender>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<EmailOptions>>().Value;

            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
            // Resend rejects requests without a User-Agent.
            client.DefaultRequestHeaders.UserAgent.ParseAdd("WardlineAI");
        });

        // Scoped, not singleton: the typed HttpClient must be re-resolved so its
        // handler is recycled. The real sender is used only when a key is set.
        services.AddScoped<IEmailSender>(provider =>
            provider.GetRequiredService<IOptions<EmailOptions>>().Value.IsConfigured
                ? provider.GetRequiredService<HttpEmailSender>()
                : ActivatorUtilities.CreateInstance<LoggingEmailSender>(provider));

        services.AddScoped<SosNotificationService>();
        services.AddSingleton<SosNotificationQueue>();
        services.AddHostedService<SosNotificationWorker>();

        return services;
    }

    public static IServiceCollection AddWardlineAccounts(this IServiceCollection services)
    {
        // Singletons: the hasher holds the one decoy hash that makes an unknown
        // username cost what a known one does, and the throttle has to remember
        // attempts across requests.
        services.AddSingleton<IPasswordHashing, IdentityPasswordHashing>();
        services.AddSingleton<CredentialThrottle>();

        services.AddScoped<AccountService>();
        services.AddScoped<JuryAccountSeeder>();
        services.AddScoped<AdminAccountSeeder>();

        return services;
    }

    public static IServiceCollection AddWardlineRateLimiting(this IServiceCollection services)
    {
        services.AddSingleton<ChatRateLimiter>();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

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

            // Keyed by IP alone, never by user: the point is to cap how many
            // sessions one address can mint, and a caller may already hold one.
            options.AddPolicy("session", httpContext =>
            {
                var rateLimiting = RateLimitingOptionsFor(httpContext);

                return RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = rateLimiting.SessionPermitLimit,
                        Window = TimeSpan.FromSeconds(rateLimiting.SessionWindowSeconds),
                        QueueLimit = 0,
                    });
            });

            // /auth/login and /account/claim. Keyed by IP alone, never by
            // user: a caller logging in has no token, and one who is claiming a
            // username has an anonymous token that costs nothing to replace, so
            // partitioning by it would let an attacker have a fresh bucket per
            // attempt. The other half of the defence is keyed on the username
            // itself (CredentialThrottle), which an attacker cannot change
            // without giving up on the account they are after.
            options.AddPolicy("credentials", httpContext =>
            {
                var rateLimiting = RateLimitingOptionsFor(httpContext);

                return RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = rateLimiting.LoginPermitLimit,
                        Window = TimeSpan.FromSeconds(rateLimiting.LoginWindowSeconds),
                        QueueLimit = 0,
                    });
            });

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
            client.DefaultRequestHeaders.Add(AiServiceClient.ApiKeyHeader, options.ApiKey);
        });

        return services;
    }

    public static IServiceCollection AddWardlineRiskScoring(this IServiceCollection services)
    {
        services.AddScoped<ScoringService>();

        return services;
    }

    public static IServiceCollection AddWardlinePlanGeneration(this IServiceCollection services)
    {
        services.AddScoped<PlanGeneratorService>();

        return services;
    }
}
