using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Accounts;

public enum PasswordCheck
{
    Failed,

    Succeeded,

    // Right password, hash made with weaker parameters than are configured now.
    SucceededNeedsRehash,
}

public interface IPasswordHashing
{
    string Hash(string password);

    PasswordCheck Check(string storedHash, string password);

    // Burns the same work as a real check, for a username that does not exist,
    // so the two take the same time.
    void CheckNothing(string password);
}

// A thin wrapper over ASP.NET Core Identity's PasswordHasher<User>, which ships
// in the ASP.NET Core shared framework -- no package reference, no hand-rolled
// crypto. Verified rather than assumed (see AccountHashingTests): the IdentityV3
// format it writes is PBKDF2-HMAC-SHA512 with a 16-byte cryptographically random
// salt per password and a 32-byte subkey, and it stores the PRF, the iteration
// count and the salt length in the payload, so changing the configured
// iteration count never strands an existing hash. Its comparison is
// CryptographicOperations.FixedTimeEquals.
public sealed class IdentityPasswordHashing : IPasswordHashing
{
    private readonly PasswordHasher<User> _hasher;

    // One throwaway hash, made at construction with the configured parameters,
    // so CheckNothing costs exactly what a real verification costs. Its password
    // is random and never leaves this object.
    private readonly string _decoyHash;

    public IdentityPasswordHashing(IOptions<AccountOptions> options)
    {
        _hasher = new PasswordHasher<User>(Options.Create(new PasswordHasherOptions
        {
            CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3,
            IterationCount = options.Value.PasswordIterationCount,
        }));

        _decoyHash = _hasher.HashPassword(new User(), Guid.NewGuid().ToString("N"));
    }

    public string Hash(string password) => _hasher.HashPassword(new User(), password);

    public PasswordCheck Check(string storedHash, string password)
    {
        // VerifyHashedPassword throws FormatException on a stored value that is
        // not base64. A row that somehow holds one is a failed login, not a 500.
        try
        {
            return _hasher.VerifyHashedPassword(new User(), storedHash, password) switch
            {
                PasswordVerificationResult.Success => PasswordCheck.Succeeded,
                PasswordVerificationResult.SuccessRehashNeeded => PasswordCheck.SucceededNeedsRehash,
                _ => PasswordCheck.Failed,
            };
        }
        catch (FormatException)
        {
            return PasswordCheck.Failed;
        }
    }

    public void CheckNothing(string password) => _hasher.VerifyHashedPassword(new User(), _decoyHash, password);
}
