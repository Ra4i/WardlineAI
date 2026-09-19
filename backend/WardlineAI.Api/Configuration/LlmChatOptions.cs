using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

// The LLM provider the companion chat (TASK-018/020) talks to directly, now
// that ai-service's /chat has been retired — see LlmChatService.
//
// ApiKey is never checked in: appsettings.json and appsettings.Development.json
// both leave it empty, exactly like Jwt:SigningKey and Encryption:Key, and it
// is set with `dotnet user-secrets set "LlmChat:ApiKey" "..."` locally and
// through real secret storage in deployment. Nothing in this codebase is
// allowed to log it — see LlmChatService.
public class LlmChatOptions
{
    public const string SectionName = "LlmChat";

    [Required(AllowEmptyStrings = false)]
    public string ApiKey { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = false)]
    [Url]
    public string BaseUrl { get; set; } = "https://api.anthropic.com";

    [Required(AllowEmptyStrings = false)]
    public string Model { get; set; } = "claude-sonnet-5";

    [Range(1, 300)]
    public int TimeoutSeconds { get; set; } = 60;

    [Range(1, 8192)]
    public int MaxTokens { get; set; } = 1024;
}
