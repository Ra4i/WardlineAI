using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Tests;

// Mints tokens the way the API does, but with a clock the test controls, so
// expiry can be exercised without waiting three months.
internal static class TestTokens
{
    public static string Issue(
        WardlineApiFactory factory,
        Guid userId,
        DateTimeOffset? issuedAt = null,
        string? signingKey = null)
    {
        var options = factory.Services.GetRequiredService<IOptions<JwtOptions>>().Value;

        if (signingKey is not null)
        {
            options = Clone(options);
            options.SigningKey = signingKey;
        }

        var clock = new FixedTimeProvider(issuedAt ?? DateTimeOffset.UtcNow);

        return new SessionTokenService(Options.Create(options), clock).Issue(userId).Token;
    }

    // Already expired by a full day, comfortably past the configured clock skew.
    public static string IssueExpired(WardlineApiFactory factory, Guid userId)
    {
        var lifetimeDays = factory.Services.GetRequiredService<IOptions<JwtOptions>>().Value.TokenLifetimeDays;

        return Issue(factory, userId, DateTimeOffset.UtcNow.AddDays(-(lifetimeDays + 1)));
    }

    private static JwtOptions Clone(JwtOptions source) => new()
    {
        SigningKey = source.SigningKey,
        Issuer = source.Issuer,
        Audience = source.Audience,
        TokenLifetimeDays = source.TokenLifetimeDays,
        ClockSkewSeconds = source.ClockSkewSeconds,
    };

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
