using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class AiServiceOptions
{
    public const string SectionName = "AiService";

    public const int MinimumApiKeyLength = 16;

    // Braces are doubled: an attribute's ErrorMessage is a format string.
    private const string ApiKeyHelp =
        "Generate one with `openssl rand -hex 32` (bash) or, in PowerShell, "
        + "`$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); "
        + "-join ($b | ForEach-Object {{ $_.ToString('x2') }})`, "
        + "and set AI_SERVICE_API_KEY in .env (the AI service reads the same value).";

    [Required(AllowEmptyStrings = false)]
    [Url]
    public string BaseUrl { get; set; } = string.Empty;

    // Sent as X-Api-Key on every request; the AI service refuses anything else.
    [Required(AllowEmptyStrings = false, ErrorMessage = "AiService:ApiKey is required. " + ApiKeyHelp)]
    [MinLength(MinimumApiKeyLength, ErrorMessage = "AiService:ApiKey must be at least 16 characters. " + ApiKeyHelp)]
    public string ApiKey { get; set; } = string.Empty;

    [Range(1, 300)]
    public int TimeoutSeconds { get; set; } = 10;

    // Pause before the single retry of an idempotent call.
    [Range(0, 10_000)]
    public int RetryDelayMilliseconds { get; set; } = 500;
}
