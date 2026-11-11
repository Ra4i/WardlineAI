using System.Buffers.Binary;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Tests;

// What the chosen primitive actually does, rather than what its documentation
// is assumed to say. These run without a database.
public class AccountHashingTests
{
    [Fact]
    public void A_hash_is_the_identity_v3_format_pbkdf2_hmac_sha512_with_the_configured_iterations()
    {
        const int iterations = 12_345;

        var hash = Hashing(iterations).Hash("correct horse battery staple");

        var payload = Convert.FromBase64String(hash);

        // 1 format marker + 4 PRF + 4 iterations + 4 salt length + 16 salt + 32 subkey.
        Assert.Equal(61, payload.Length);

        // 0x01 is the marker PasswordHasher writes for IdentityV3.
        Assert.Equal(0x01, payload[0]);

        // KeyDerivationPrf.HMACSHA512 is 2.
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32BigEndian(payload.AsSpan(1, 4)));

        Assert.Equal((uint)iterations, BinaryPrimitives.ReadUInt32BigEndian(payload.AsSpan(5, 4)));

        Assert.Equal(16u, BinaryPrimitives.ReadUInt32BigEndian(payload.AsSpan(9, 4)));
    }

    [Fact]
    public void The_same_password_hashes_differently_every_time_so_the_salt_is_per_password()
    {
        var hashing = Hashing();

        var hashes = Enumerable.Range(0, 5).Select(_ => hashing.Hash("same password")).ToList();

        Assert.Equal(hashes.Count, hashes.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void The_right_password_verifies_and_a_wrong_one_does_not()
    {
        var hashing = Hashing();
        var hash = hashing.Hash("correct horse battery staple");

        Assert.Equal(PasswordCheck.Succeeded, hashing.Check(hash, "correct horse battery staple"));
        Assert.Equal(PasswordCheck.Failed, hashing.Check(hash, "Correct horse battery staple"));
        Assert.Equal(PasswordCheck.Failed, hashing.Check(hash, "correct horse battery stapl"));
        Assert.Equal(PasswordCheck.Failed, hashing.Check(hash, string.Empty));
    }

    [Fact]
    public void Nothing_is_trimmed_so_a_password_with_edge_whitespace_is_its_own_password()
    {
        var hashing = Hashing();
        var hash = hashing.Hash("  spaced out  ");

        Assert.Equal(PasswordCheck.Succeeded, hashing.Check(hash, "  spaced out  "));
        Assert.Equal(PasswordCheck.Failed, hashing.Check(hash, "spaced out"));
    }

    // Raising the iteration count must never strand an account: the count is in
    // the payload, so an old hash still verifies and says it wants re-hashing.
    [Fact]
    public void A_hash_made_with_fewer_iterations_still_verifies_and_asks_to_be_rehashed()
    {
        var old = Hashing(iterations: 10_000).Hash("correct horse battery staple");

        Assert.Equal(
            PasswordCheck.SucceededNeedsRehash,
            Hashing(iterations: 20_000).Check(old, "correct horse battery staple"));
    }

    [Fact]
    public void A_hash_made_with_more_iterations_than_are_configured_is_still_accepted_as_is()
    {
        var stronger = Hashing(iterations: 20_000).Hash("correct horse battery staple");

        Assert.Equal(
            PasswordCheck.Succeeded,
            Hashing(iterations: 10_000).Check(stronger, "correct horse battery staple"));
    }

    // PasswordHasher throws FormatException on a stored value that is not
    // base64. A corrupted row is a failed login, not a 500.
    [Theory]
    [InlineData("")]
    [InlineData("not base64 at all !!")]
    [InlineData("AAAA")]
    [InlineData("AQAAAAIAAA==")]
    public void A_stored_hash_that_is_not_a_hash_fails_instead_of_throwing(string stored)
    {
        Assert.Equal(PasswordCheck.Failed, Hashing().Check(stored, "any password"));
    }

    [Fact]
    public void Checking_nothing_does_not_throw_whatever_it_is_handed()
    {
        var hashing = Hashing();

        hashing.CheckNothing(string.Empty);
        hashing.CheckNothing("any password");
        hashing.CheckNothing(new string('x', 128));
    }

    // The framework's own default is lower than what this app configures.
    [Fact]
    public void The_configured_iteration_count_is_at_least_the_owasp_figure_for_this_prf()
    {
        Assert.True(new AccountOptions().PasswordIterationCount >= 210_000);

        Assert.True(
            new AccountOptions().PasswordIterationCount > new PasswordHasherOptions().IterationCount,
            "The app should not be weaker than it would be with no configuration at all.");
    }

    [Fact]
    public void The_configured_mode_is_the_current_identity_format_not_the_v2_compatibility_one()
    {
        // Guards the one option that would silently halve the work: IdentityV2
        // is PBKDF2-HMAC-SHA1 at 1000 iterations and ignores IterationCount.
        var payload = Convert.FromBase64String(Hashing(iterations: 11_111).Hash("password"));

        Assert.Equal(0x01, payload[0]);
        Assert.Equal(11_111u, BinaryPrimitives.ReadUInt32BigEndian(payload.AsSpan(5, 4)));
    }

    // Low on purpose: these tests are about format and behaviour, not cost.
    private static IdentityPasswordHashing Hashing(int iterations = 10_000) =>
        new(Options.Create(new AccountOptions { PasswordIterationCount = iterations }));
}
