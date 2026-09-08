using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Encryption;

// AES-256-GCM, one key for the whole deployment.
//
// Every call generates a fresh 96-bit nonce and lays out the result as
// version(1) || nonce(12) || tag(16) || ciphertext, so a column holds
// everything Decrypt needs and nothing else has to be tracked per row. GCM's
// tag is what turns "encrypted" into "encrypted and tamper evident" — a
// flipped byte in the bytea column fails Decrypt loudly instead of silently
// handing back garbage as somebody's phone number.
//
// The version byte is TASK-030's rotation groundwork: every ciphertext this
// service produces is stamped with EncryptionOptions.KeyVersion, and Decrypt
// refuses anything stamped otherwise rather than guessing which key it was
// meant for. There is only one key and one version configured today — an
// actual rotation job (multiple live keys, re-encrypting old rows) is
// future work — but the stamp means that job will not need a schema change
// or a big-bang migration to arrive: the bytea column already carries what
// it needs.
public sealed class AesGcmEncryptionService : IEncryptionService
{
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

        if (_key.Length is not (16 or 24 or 32))
        {
            throw new InvalidOperationException(
                "Encryption:Key must decode to 16, 24 or 32 bytes for AES-128/192/256.");
        }

        // KeyVersion is validated to [1, 255] by data annotations before this
        // constructor ever runs — see EncryptionOptions — so the narrowing
        // below always fits in a byte.
        _keyVersion = (byte)configured.KeyVersion;
    }

    public byte[] Encrypt(string plaintext)
    {
        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);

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

    // Throws DecryptionException — never a raw CryptographicException — for
    // every way this can fail: too short to contain a header, a key version
    // this service is not configured to read, or a tampered/corrupt payload
    // that fails GCM's authentication tag. The message never includes the
    // ciphertext or any recovered plaintext.
    public string Decrypt(byte[] ciphertext)
    {
        if (ciphertext.Length < HeaderSize)
        {
            throw new DecryptionException("Ciphertext is too short to contain a version, a nonce and a tag.");
        }

        var storedVersion = ciphertext[0];

        if (storedVersion != _keyVersion)
        {
            // The groundwork this task asks for, not rotation itself: with
            // only one key configured, a stamp from any other version has no
            // second key here to be decrypted with.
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
            // Tampered or corrupted — GCM's own authentication is what
            // actually catches this, not the version check above.
            throw new DecryptionException(
                "Ciphertext failed authentication and could not be decrypted.", exception);
        }

        return Encoding.UTF8.GetString(plaintextBytes);
    }
}
