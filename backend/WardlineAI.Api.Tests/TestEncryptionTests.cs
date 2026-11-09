using Microsoft.Extensions.Configuration;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Tests;

// TestEncryption holds a copy of the key appsettings.Test.json gives the API,
// so that a test can read an encrypted column without the API's DI. These
// tests are what keeps the copy honest: change the key or the version in one
// place and this file fails, instead of every assertion that reads a message
// back failing for no visible reason.
public class TestEncryptionTests
{
    [Fact]
    public void The_key_is_the_one_the_api_is_configured_with()
    {
        Assert.Equal(TestEncryption.Key, Configured("Key"));
    }

    [Fact]
    public void The_key_version_is_the_one_the_api_is_configured_with()
    {
        Assert.Equal(Configured("KeyVersion"), TestEncryption.KeyVersion.ToString());
    }

    [Fact]
    public void The_two_services_built_from_that_key_agree()
    {
        var api = TestEncryption.Build(Configured("Key")!, int.Parse(Configured("KeyVersion")!));

        Assert.Equal("Текст от приложението.", TestEncryption.Decrypt(api.Encrypt("Текст от приложението.")));
        Assert.Equal("Текст от теста.", api.Decrypt(TestEncryption.Encrypt("Текст от теста.")));
    }

    [Fact]
    public void A_different_key_version_is_rejected_rather_than_read_as_rubbish()
    {
        var other = TestEncryption.Build(TestEncryption.Key, TestEncryption.KeyVersion + 1);

        var exception = Assert.Throws<DecryptionException>(
            () => other.Decrypt(TestEncryption.Encrypt("Текст.")));

        Assert.Contains("key version", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    // The same two files, in the same order, that WardlineApiFactory stacks:
    // the base settings and then the test overrides.
    private static string? Configured(string key) =>
        new ConfigurationBuilder()
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Test.json", optional: false)
            .Build()[$"{EncryptionOptions.SectionName}:{key}"];
}
