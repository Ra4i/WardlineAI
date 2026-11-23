using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Entities;

namespace WardlineAI.Api.Authentication;

public sealed class SessionTokenService(IOptions<JwtOptions> options, TimeProvider timeProvider)
{
    private readonly JwtOptions _options = options.Value;

    // The anonymous path. Carries no role, and cannot be made to: POST /session
    // calls this one, so a session token is never an admin token however the
    // database happens to describe that GUID.
    public (string Token, DateTimeOffset ExpiresAt) Issue(Guid userId) => Issue(userId, UserRole.User);

    // The credentialled path, for POST /auth/login only. A role claim is added
    // only for an admin; a normal account gets a token identical to the
    // anonymous one, so the claim's presence is itself the privilege.
    public (string Token, DateTimeOffset ExpiresAt) Issue(Guid userId, UserRole role)
    {
        var issuedAt = timeProvider.GetUtcNow();

        // The only difference the role makes to the token besides the claim.
        var expiresAt = role is UserRole.Admin
            ? issuedAt.AddMinutes(_options.AdminTokenLifetimeMinutes)
            : issuedAt.AddDays(_options.TokenLifetimeDays);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            IssuedAt = issuedAt.UtcDateTime,
            NotBefore = issuedAt.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                .. role is UserRole.Admin
                    ? new[] { new Claim(UserRoles.ClaimType, UserRoles.ToWire(role)) }
                    : [],
            ]),
            SigningCredentials = new SigningCredentials(SigningKey(_options), SecurityAlgorithms.HmacSha256),
        };

        return (new JsonWebTokenHandler().CreateToken(descriptor), expiresAt);
    }

    public static SymmetricSecurityKey SigningKey(JwtOptions options) =>
        new(Encoding.UTF8.GetBytes(options.SigningKey));
}
