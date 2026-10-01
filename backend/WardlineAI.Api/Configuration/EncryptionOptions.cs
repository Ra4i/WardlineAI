using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class EncryptionOptions
{
    public const string SectionName = "Encryption";

    [Required(AllowEmptyStrings = false)]
    public string Key { get; set; } = string.Empty;

    [Range(1, 255)]
    public int KeyVersion { get; set; } = 1;
}
