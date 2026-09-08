using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

// Backs AesGcmEncryptionService, the AES-256-GCM implementation TASK-022's
// trusted-contact rows and every other encrypted field go through — see
// IEncryptionService. A single symmetric key from configuration, the same
// way JwtOptions.SigningKey is: no KMS, no per-tenant keys, and — see
// KeyVersion below — no rotation job yet either. TASK-030 is this file's
// whole scope; a real key-management story is still future work.
public class EncryptionOptions
{
    public const string SectionName = "Encryption";

    // Base64-encoded, 32 bytes once decoded (AES-256). Supplied through
    // configuration/environment only — never committed, same rule as
    // JwtOptions.SigningKey.
    [Required(AllowEmptyStrings = false)]
    public string Key { get; set; } = string.Empty;

    // Stamped onto every ciphertext this service produces, and the only
    // version it can currently decrypt — TASK-030's version-tagging
    // groundwork, not a rotation job. Rotating the key later means picking a
    // new value here alongside a new Key; until an actual rotation job
    // exists to re-encrypt old rows under it, a ciphertext stamped with any
    // other version fails to decrypt with a clear, catchable
    // DecryptionException instead of silently using the wrong key.
    [Range(1, 255)]
    public int KeyVersion { get; set; } = 1;
}
