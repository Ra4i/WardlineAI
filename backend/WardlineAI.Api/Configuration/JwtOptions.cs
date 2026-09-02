using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class JwtOptions
{
    public const string SectionName = "Jwt";

    // Supplied through configuration/environment only — never committed.
    [Required(AllowEmptyStrings = false)]
    [MinLength(32)]
    public string SigningKey { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = false)]
    public string Issuer { get; set; } = "WardlineAI";

    [Required(AllowEmptyStrings = false)]
    public string Audience { get; set; } = "WardlineAI";

    // Long-lived on purpose: there is no account to recover, so a user whose
    // token expires loses their history. Roughly thirteen weeks.
    [Range(1, 365)]
    public int TokenLifetimeDays { get; set; } = 90;

    // Small allowance for clock skew between the API and its clients.
    [Range(0, 300)]
    public int ClockSkewSeconds { get; set; } = 30;
}
