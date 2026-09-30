using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class DatabaseOptions
{
    public const string SectionName = "Database";

    [Required(AllowEmptyStrings = false)]
    public string ConnectionString { get; set; } = string.Empty;

    public bool AutoMigrate { get; set; } = true;
}
