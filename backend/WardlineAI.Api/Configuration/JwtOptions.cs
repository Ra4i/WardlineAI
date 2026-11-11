using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required(AllowEmptyStrings = false)]
    [MinLength(32)]
    public string SigningKey { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = false)]
    public string Issuer { get; set; } = "WardlineAI";

    [Required(AllowEmptyStrings = false)]
    public string Audience { get; set; } = "WardlineAI";

    // Anonymous sessions and ordinary accounts. Long on purpose: for an
    // anonymous user the token is the only key to their own data, so expiring
    // it would lose that data rather than inconvenience them.
    [Range(1, 365)]
    public int TokenLifetimeDays { get; set; } = 90;

    // Admin tokens, which are the only ones that can change what every user of
    // the app reads, and the only ones that live in a browser. Minutes rather
    // than days, and short enough that a token left behind on a shared machine
    // stops working while the person is still in the room. An admin has a
    // username and password to log back in with, so expiring theirs costs
    // nothing but a second login.
    [Range(1, 1440)]
    public int AdminTokenLifetimeMinutes { get; set; } = 60;

    [Range(0, 300)]
    public int ClockSkewSeconds { get; set; } = 30;
}
