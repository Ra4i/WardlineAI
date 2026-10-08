using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class EmailOptions
{
    public const string SectionName = "Email";

    // Empty means "no email provider": the logging stub stays registered and the
    // API still starts. The key is a secret; set it only through the environment.
    public string ApiKey { get; set; } = string.Empty;

    // Resend's shared test sender. Until a domain is verified with Resend it can
    // only deliver to the Resend account owner's own address.
    [Required(AllowEmptyStrings = false)]
    public string FromAddress { get; set; } = "onboarding@resend.dev";

    [Required(AllowEmptyStrings = false)]
    [Url]
    public string Endpoint { get; set; } = "https://api.resend.com/emails";

    [Range(1, 300)]
    public int TimeoutSeconds { get; set; } = 10;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}
