using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class AppOptions
{
    public const string SectionName = "App";

    [Required(AllowEmptyStrings = false)]
    public string EnvironmentName { get; set; } = string.Empty;
}
