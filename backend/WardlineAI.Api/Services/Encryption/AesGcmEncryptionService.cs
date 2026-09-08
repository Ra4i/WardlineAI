using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Encryption;

// AES-256-GCM, one key for the whole deployment — see IEncryptionService for
// why this is a TASK-030 stub rather than TASK-030 itself.
//
// Every call generates a fresh 96-bit nonce and stores it alongside the
// ciphertext and the 128-bit authentication tag, in that fixed order, so a
// column holds everything Decrypt needs and nothing else has to be tracked per
// row. GCM's tag is what turns "encrypted" into "encrypted and tamper
// evident" — a flipped byte in the bytea column fails Decrypt loudly instead
// of silently handing back garbage as somebody's phone number.
public sealed class AesGcmEncryptionService : IEncryptionService
{
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[] _key;

    public AesGcmEncryptionService(IOptions<EncryptionOptions> options)
    {
        try
        {
            _key = Convert.FromBase64String(options.Value.Key);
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

        var result = new byte[NonceSize + TagSize + ciphertext.Length];
        Buffer.BlockCopy(nonce, 0, result, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, result, NonceSize, TagSize);
        Buffer.BlockCopy(ciphertext, 0, result, NonceSize + TagSize, ciphertext.Length);

        return result;
    }

    public string Decrypt(byte[] ciphertext)
    {
        if (ciphertext.Length < NonceSize + TagSize)
        {
            throw new CryptographicException("Ciphertext is too short to contain a nonce and a tag.");
        }

        var nonce = ciphertext[..NonceSize];
        var tag = ciphertext[NonceSize..(NonceSize + TagSize)];
        var actualCiphertext = ciphertext[(NonceSize + TagSize)..];

        var plaintextBytes = new byte[actualCiphertext.Length];

        using (var aes = new AesGcm(_key, TagSize))
        {
            aes.Decrypt(nonce, actualCiphertext, tag, plaintextBytes);
        }

        return Encoding.UTF8.GetString(plaintextBytes);
    }
}
