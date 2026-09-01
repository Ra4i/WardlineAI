using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class AiServiceOptions
{
    public const string SectionName = "AiService";

    [Required(AllowEmptyStrings = false)]
    [Url]
    public string BaseUrl { get; set; } = string.Empty;

    [Range(1, 300)]
    public int TimeoutSeconds { get; set; } = 30;
}
