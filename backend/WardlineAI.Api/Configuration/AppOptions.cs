using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class AppOptions
{
    public const string SectionName = "App";

    // Defaults to the host environment name when not set explicitly.
    [Required(AllowEmptyStrings = false)]
    public string EnvironmentName { get; set; } = string.Empty;
}
