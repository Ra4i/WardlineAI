using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Encryption;

public sealed class AesGcmEncryptionService : IEncryptionService
{
    // Blob layout: [key version | nonce | GCM tag | ciphertext]. The version
    // byte is what will let a future key rotation find the right key.
    private const int VersionSize = 1;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int HeaderSize = VersionSize + NonceSize + TagSize;

    private readonly byte[] _key;
    private readonly byte _keyVersion;

    public AesGcmEncryptionService(IOptions<EncryptionOptions> options)
    {
        var configured = options.Value;

        try
        {
            _key = Convert.FromBase64String(configured.Key);
        }
        catch (FormatException exception)
        {
            throw new InvalidOperationException(
                "Encryption:Key must be base64-encoded.", exception);
        }

        if (!EncryptionOptions.ValidKeyLengthsInBytes.Contains(_key.Length))
        {
            throw new InvalidOperationException(
                "Encryption:Key must decode to 16, 24 or 32 bytes for AES-128/192/256.");
        }

        _keyVersion = (byte)configured.KeyVersion;
    }

    public byte[] Encrypt(string plaintext)
    {
        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);

        // Fresh random nonce per call; reusing one under the same key would
        // break GCM's confidentiality and authenticity guarantees.
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var ciphertext = new byte[plaintextBytes.Length];
        var tag = new byte[TagSize];

        using (var aes = new AesGcm(_key, TagSize))
        {
            aes.Encrypt(nonce, plaintextBytes, ciphertext, tag);
        }

        var result = new byte[HeaderSize + ciphertext.Length];
        result[0] = _keyVersion;
        Buffer.BlockCopy(nonce, 0, result, VersionSize, NonceSize);
        Buffer.BlockCopy(tag, 0, result, VersionSize + NonceSize, TagSize);
        Buffer.BlockCopy(ciphertext, 0, result, HeaderSize, ciphertext.Length);

        return result;
    }

    public string Decrypt(byte[] ciphertext)
    {
        if (ciphertext.Length < HeaderSize)
        {
            throw new DecryptionException("Ciphertext is too short to contain a version, a nonce and a tag.");
        }

        var storedVersion = ciphertext[0];

        // Only one key is held, so a mismatch is a clear error rather than a
        // confusing authentication failure further down.
        if (storedVersion != _keyVersion)
        {
            throw new DecryptionException(
                $"Ciphertext key version {storedVersion} does not match the configured key version {_keyVersion}.");
        }

        var nonce = ciphertext[VersionSize..(VersionSize + NonceSize)];
        var tag = ciphertext[(VersionSize + NonceSize)..HeaderSize];
        var actualCiphertext = ciphertext[HeaderSize..];

        var plaintextBytes = new byte[actualCiphertext.Length];

        try
        {
            using var aes = new AesGcm(_key, TagSize);
            aes.Decrypt(nonce, actualCiphertext, tag, plaintextBytes);
        }
        catch (CryptographicException exception)
        {
            throw new DecryptionException(
                "Ciphertext failed authentication and could not be decrypted.", exception);
        }

        return Encoding.UTF8.GetString(plaintextBytes);
    }
}
