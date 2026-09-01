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
}
