using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Tests;

public class AesGcmEncryptionServiceTests
{
    private static AesGcmEncryptionService CreateService(string? base64Key = null) =>
        new(Options.Create(new EncryptionOptions
        {
            Key = base64Key ?? Convert.ToBase64String("a-32-byte-test-key-for-aes-256!!"u8.ToArray()),
        }));

    [Fact]
    public void Encrypting_then_decrypting_returns_the_original_value()
    {
        var service = CreateService();

        var ciphertext = service.Encrypt("+1 555-0100");

        Assert.Equal("+1 555-0100", service.Decrypt(ciphertext));
    }

    [Fact]
    public void The_stored_bytes_never_contain_the_plaintext()
    {
        var service = CreateService();

        var plaintext = "Jordan Alvarez";
        var ciphertext = service.Encrypt(plaintext);

        Assert.DoesNotContain(
            plaintext, System.Text.Encoding.Latin1.GetString(ciphertext), StringComparison.Ordinal);
    }

    [Fact]
    public void Two_encryptions_of_the_same_value_produce_different_ciphertext()
    {
        var service = CreateService();

        var first = service.Encrypt("same value");
        var second = service.Encrypt("same value");

        // A fresh random nonce per call, so the ciphertext never repeats even
        // for identical input — otherwise two contacts who share a name would
        // be visibly identical in the database.
        Assert.False(first.SequenceEqual(second));
        Assert.Equal("same value", service.Decrypt(first));
        Assert.Equal("same value", service.Decrypt(second));
    }

    [Fact]
    public void A_tampered_ciphertext_fails_to_decrypt_rather_than_returning_garbage()
    {
        var service = CreateService();
        var ciphertext = service.Encrypt("tamper me");

        ciphertext[^1] ^= 0xFF;

        Assert.Throws<System.Security.Cryptography.AuthenticationTagMismatchException>(
            () => service.Decrypt(ciphertext));
    }

    [Fact]
    public void An_empty_string_round_trips()
    {
        var service = CreateService();

        Assert.Equal(string.Empty, service.Decrypt(service.Encrypt(string.Empty)));
    }

    [Fact]
    public void Unicode_content_round_trips()
    {
        var service = CreateService();

        var value = "Мария Петрова — доверен контакт";
        Assert.Equal(value, service.Decrypt(service.Encrypt(value)));
    }

    [Fact]
    public void A_key_of_the_wrong_length_is_refused_at_construction()
    {
        var badKey = Convert.ToBase64String("too-short"u8.ToArray());

        Assert.Throws<InvalidOperationException>(() => CreateService(badKey));
    }

    [Fact]
    public void A_non_base64_key_is_refused_at_construction()
    {
        Assert.Throws<InvalidOperationException>(() => CreateService("not base64!!! ###"));
    }
}
