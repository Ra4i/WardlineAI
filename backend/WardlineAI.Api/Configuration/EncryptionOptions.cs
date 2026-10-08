using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

public class EncryptionOptions : IValidatableObject
{
    public const string SectionName = "Encryption";

    // AES-128, AES-192 and AES-256. Read by AesGcmEncryptionService as well, so
    // startup validation and the service cannot disagree about a valid key.
    public static readonly IReadOnlyList<int> ValidKeyLengthsInBytes = [16, 24, 32];

    private const string Placeholder = "CHANGE_ME";

    private const string HowToGenerate =
        "Generate one with `openssl rand -base64 32` (bash) or, in PowerShell, "
        + "`$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); "
        + "[Convert]::ToBase64String($b)`, and set ENCRYPTION_KEY in .env.";

    [Required(AllowEmptyStrings = false)]
    public string Key { get; set; } = string.Empty;

    [Range(1, 255)]
    public int KeyVersion { get; set; } = 1;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var problem = KeyProblem();

        if (problem is not null)
        {
            yield return new ValidationResult($"Encryption:Key {problem} {HowToGenerate}", [nameof(Key)]);
        }
    }

    private string? KeyProblem()
    {
        if (Key.StartsWith(Placeholder, StringComparison.OrdinalIgnoreCase))
        {
            return $"is still the {Placeholder} placeholder.";
        }

        byte[] decoded;

        try
        {
            decoded = Convert.FromBase64String(Key);
        }
        catch (FormatException)
        {
            return "must be base64-encoded.";
        }

        return ValidKeyLengthsInBytes.Contains(decoded.Length)
            ? null
            : $"must decode to {string.Join(", ", ValidKeyLengthsInBytes)} bytes, but decodes to {decoded.Length}.";
    }
}
