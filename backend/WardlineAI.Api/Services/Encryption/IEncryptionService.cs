namespace WardlineAI.Api.Services.Encryption;

// TASK-030 STUB: the seam TASK-022 (and anything else that must never hold a
// contact's name or number in plaintext) depends on. AesGcmEncryptionService is
// a genuine, working implementation — round-trips correctly, and a row read
// from Postgres is unreadable without the key — but it is not TASK-030's
// answer: there is no key rotation, no per-tenant key, no KMS. TASK-030 owns
// swapping the registration in ServiceCollectionExtensions.AddWardlineEncryption
// for a real implementation; every caller here only ever depends on this
// interface, so that swap touches nothing else.
public interface IEncryptionService
{
    byte[] Encrypt(string plaintext);

    string Decrypt(byte[] ciphertext);
}
