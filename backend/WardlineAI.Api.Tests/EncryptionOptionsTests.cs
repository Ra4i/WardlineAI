using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Tests;

public class EncryptionOptionsTests
{
    // Resolves the options the way the API does at startup, so the assertions
    // cover the same validation that stops a bad key before the host runs.
    private static string? ErrorFor(string key)
    {
        using var provider = new ServiceCollection()
            .AddOptions<EncryptionOptions>()
            .Configure(options => options.Key = key)
            .ValidateDataAnnotations()
            .Services
            .BuildServiceProvider();

        try
        {
            _ = provider.GetRequiredService<IOptions<EncryptionOptions>>().Value;

            return null;
        }
        catch (OptionsValidationException exception)
        {
            return exception.Message;
        }
    }

    private static string KeyOfLength(int bytes) => Convert.ToBase64String(new byte[bytes]);

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    [InlineData(32)]
    public void A_valid_key_is_accepted(int bytes)
    {
        Assert.Null(ErrorFor(KeyOfLength(bytes)));
    }

    [Fact]
    public void The_key_the_test_environment_uses_is_accepted()
    {
        Assert.Null(ErrorFor("dGVzdC1lbmNyeXB0aW9uLWtleS0zMi1ieXRlcyEhISE="));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_key_is_refused(string key)
    {
        var error = ErrorFor(key);

        Assert.NotNull(error);
        Assert.Contains("Key", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("CHANGE_ME")]
    [InlineData("change_me")]
    [InlineData("CHANGE_ME_see_README")]
    public void The_placeholder_is_refused_and_named(string key)
    {
        var error = ErrorFor(key);

        Assert.NotNull(error);
        Assert.Contains("Encryption:Key", error, StringComparison.Ordinal);
        Assert.Contains("CHANGE_ME", error, StringComparison.Ordinal);
    }

    [Fact]
    public void A_key_that_is_not_base64_is_refused()
    {
        var error = ErrorFor("this is not base64!");

        Assert.NotNull(error);
        Assert.Contains("base64", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(15)]
    [InlineData(17)]
    [InlineData(31)]
    [InlineData(33)]
    [InlineData(64)]
    public void A_key_of_the_wrong_length_is_refused_with_the_length_it_has(int bytes)
    {
        var error = ErrorFor(KeyOfLength(bytes));

        Assert.NotNull(error);
        Assert.Contains("16, 24, 32", error, StringComparison.Ordinal);
        Assert.Contains($"decodes to {bytes}", error, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_refusal_says_how_to_generate_a_key()
    {
        foreach (var key in new[] { "CHANGE_ME", "not base64!", KeyOfLength(8) })
        {
            var error = ErrorFor(key);

            Assert.NotNull(error);
            Assert.Contains("openssl rand -base64 32", error, StringComparison.Ordinal);
            Assert.Contains("ENCRYPTION_KEY", error, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_service_and_the_options_agree_on_which_lengths_are_valid()
    {
        Assert.Equal([16, 24, 32], EncryptionOptions.ValidKeyLengthsInBytes);

        foreach (var bytes in new[] { 15, 16, 24, 32, 33 })
        {
            var valid = EncryptionOptions.ValidKeyLengthsInBytes.Contains(bytes);
            var options = Options.Create(new EncryptionOptions { Key = KeyOfLength(bytes) });

            if (valid)
            {
                _ = new AesGcmEncryptionService(options);
            }
            else
            {
                Assert.Throws<InvalidOperationException>(() => new AesGcmEncryptionService(options));
            }
        }
    }
}
