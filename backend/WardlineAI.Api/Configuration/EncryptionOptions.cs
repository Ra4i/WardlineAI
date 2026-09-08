using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

// TASK-030 STUB: this backs the working AES-256-GCM implementation
// (AesGcmEncryptionService) that TASK-022 stores trusted-contact info through,
// so a real key management story (rotation, a KMS-backed key, per-tenant keys)
// never has to exist for TrustedContact rows to be genuinely encrypted rather
// than plaintext-with-extra-steps. TASK-030 owns replacing this; until then a
// single symmetric key from configuration is the whole story, the same way
// JwtOptions.SigningKey is.
public class EncryptionOptions
{
    public const string SectionName = "Encryption";

    // Base64-encoded, 32 bytes once decoded (AES-256). Supplied through
    // configuration/environment only — never committed, same rule as
    // JwtOptions.SigningKey.
    [Required(AllowEmptyStrings = false)]
    public string Key { get; set; } = string.Empty;
}
