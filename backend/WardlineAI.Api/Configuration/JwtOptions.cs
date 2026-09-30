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

    [Range(1, 365)]
    public int TokenLifetimeDays { get; set; } = 90;

    [Range(0, 300)]
    public int ClockSkewSeconds { get; set; } = 30;
}
