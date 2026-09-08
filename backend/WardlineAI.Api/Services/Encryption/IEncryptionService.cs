namespace WardlineAI.Api.Services.Encryption;

// The seam TASK-022 (and anything else that must never hold a contact's name
// or number in plaintext) depends on. AesGcmEncryptionService is the one
// implementation: round-trips correctly, a row read from Postgres is
// unreadable without the key, and every ciphertext carries a key-version
// stamp — see EncryptionOptions.KeyVersion. There is still no per-tenant
// key, no KMS, and no rotation job that re-encrypts old rows under a new
// key; a caller that only ever depends on this interface is what lets that
// arrive later without touching anything but the implementation and its
// registration in ServiceCollectionExtensions.AddWardlineEncryption.
//
// Decrypt throws DecryptionException — never a raw exception from
// System.Security.Cryptography — for every way a decrypt can fail: corrupt
// or tampered ciphertext, or a stored key version this deployment is not
// configured to read.
public interface IEncryptionService
{
    byte[] Encrypt(string plaintext);

    string Decrypt(byte[] ciphertext);
}
