using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Services.Encryption;

namespace WardlineAI.Api.Tests;

// Lets a test read what the API wrote to an encrypted column without going
// through the API's DI, which the raw PostgresFixture context has no access to.
//
// The key is the one appsettings.Test.json gives the API. That duplication is
// guarded: TestEncryptionTests proves this service and the API's own agree, so
// changing the key in one place without the other fails a test rather than
// quietly breaking every assertion that reads a message back.
public static class TestEncryption
{
    public const string Key = "dGVzdC1lbmNyeXB0aW9uLWtleS0zMi1ieXRlcyEhISE=";

    public const int KeyVersion = 1;

    public static readonly IEncryptionService Service = Build(Key, KeyVersion);

    public static IEncryptionService Build(string key, int keyVersion) =>
        new AesGcmEncryptionService(Options.Create(new EncryptionOptions
        {
            Key = key,
            KeyVersion = keyVersion,
        }));

    public static byte[] Encrypt(string plaintext) => Service.Encrypt(plaintext);

    public static string Decrypt(byte[] ciphertext) => Service.Decrypt(ciphertext);

    // A message as the tests want to read it: the encrypted column decrypted,
    // falling back to the plaintext column for a row the backfill has not
    // reached. Null when it holds neither.
    public static string? ContentOf(WardlineAI.Api.Entities.Chat.Message message) =>
        message.EncryptedContent is { } ciphertext ? Decrypt(ciphertext) : message.Content;

    public static string? SummaryOf(WardlineAI.Api.Entities.Chat.Conversation conversation) =>
        conversation.EncryptedSummary is { } ciphertext ? Decrypt(ciphertext) : conversation.Summary;
}
