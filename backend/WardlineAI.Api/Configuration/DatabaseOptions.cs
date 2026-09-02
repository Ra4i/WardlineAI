using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class DatabaseOptions
{
    public const string SectionName = "Database";

    [Required(AllowEmptyStrings = false)]
    public string ConnectionString { get; set; } = string.Empty;

    // Apply pending migrations at startup. On by default so a container comes
    // up with a schema; turned off for the test suite, whose fixture migrates
    // its own throwaway container and whose other tests point at a deliberately
    // unreachable database.
    public bool AutoMigrate { get; set; } = true;
}
