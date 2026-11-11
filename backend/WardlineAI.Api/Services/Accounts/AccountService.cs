using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Data;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Services.Accounts;

// Claiming a username and logging in. Anonymous use never reaches here.
public sealed class AccountService(
    WardlineDbContext database,
    IPasswordHashing hashing,
    CredentialThrottle throttle,
    IOptions<AccountOptions> options,
    TimeProvider clock)
{
    // The one answer to every failed login: unknown username, wrong password and
    // locked-out account are indistinguishable, in status code and in body.
    public const string LoginFailedMessage =
        "Грешно потребителско име или парола. Ако си опитвал няколко пъти, изчакай малко и опитай отново.";

    private readonly AccountOptions _options = options.Value;

    // Attaches a username and password to the user the caller is already signed
    // in as. The GUID does not change, so every conversation, diary entry and
    // plan stays exactly where it is.
    public async Task<AccountResponse> ClaimAsync(
        Guid userId, string? username, string? password, CancellationToken cancellationToken)
    {
        if (!UsernamePolicy.TryNormalize(
                username,
                _options.MinUsernameLength,
                _options.MaxUsernameLength,
                out var display,
                out var normalized,
                out var usernameProblem))
        {
            throw new ValidationException(usernameProblem!);
        }

        if (!PasswordPolicy.IsAcceptable(
                password, _options.MinPasswordLength, _options.MaxPasswordLength, out var passwordProblem))
        {
            throw new ValidationException(passwordProblem!);
        }

        // Before the database is touched: answering 409 for a taken username is
        // an existence oracle, and anyone can mint a token at POST /session, so
        // walking the namespace has to be slow. Counted per claimed username,
        // in addition to the per-IP policy on the endpoint.
        if (!throttle.TryBeginClaim(normalized))
        {
            throw new TooManyRequestsException(
                "Твърде много опити за това потребителско име. Изчакай малко и опитай отново.");
        }

        var user = await database.Users.SingleOrDefaultAsync(
            candidate => candidate.Id == userId, cancellationToken)
            ?? throw new UnauthorizedException();

        if (user.PasswordHash is not null)
        {
            throw new CredentialsAlreadySetException(
                "Този профил вече има потребителско име и парола. Няма как да бъдат сменени.");
        }

        if (await database.Users.AnyAsync(
                candidate => candidate.NormalizedUsername == normalized, cancellationToken))
        {
            throw new UsernameTakenException("Това потребителско име е заето. Опитай друго.");
        }

        user.Username = display;
        user.NormalizedUsername = normalized;
        user.PasswordHash = hashing.Hash(password!);
        user.UpdatedAt = clock.GetUtcNow();

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueUsernameViolation(exception))
        {
            // Two claims for the same name at once: the unique index decides,
            // and the loser gets the same answer it would have got a moment
            // earlier. The entity still carries the rejected values, so it is
            // detached rather than left for a context that would retry it.
            database.Entry(user).State = EntityState.Detached;

            throw new UsernameTakenException("Това потребителско име е заето. Опитай друго.");
        }

        return new AccountResponse(user.Id.ToString(), user.Username);
    }

    // Returns the user whose password this is, or throws the one generic
    // failure. Nothing about which of the three reasons applied reaches the
    // caller, and the work done is the same in all of them.
    public async Task<User> AuthenticateAsync(
        string? username, string? password, CancellationToken cancellationToken)
    {
        // A username that could never exist (wrong characters, wrong length) and
        // a username that simply does not exist get the same answer: telling
        // them apart would hand an attacker a free filter over the namespace.
        // Normalization still runs, because the throttle has to be keyed on
        // something stable even for a name that is not valid.
        var normalized = string.IsNullOrWhiteSpace(username)
            ? string.Empty
            : UsernamePolicy.Normalize(username);

        if (!throttle.TryBeginLogin(normalized))
        {
            throw new TooManyRequestsException(
                "Твърде много опити за вход. Изчакай малко и опитай отново.");
        }

        // A locked-out account answers exactly like a wrong password: same
        // status, same body, and -- because of the decoy verification -- the
        // same amount of work. Returning here without hashing anything would
        // make a lockout the one failure that answers quickly, and a stopwatch
        // would tell it apart from the other two.
        if (throttle.IsLockedOut(normalized))
        {
            hashing.CheckNothing(password ?? string.Empty);

            throw new UnauthorizedException(LoginFailedMessage);
        }

        var user = normalized.Length == 0
            ? null
            : await database.Users.SingleOrDefaultAsync(
                candidate => candidate.NormalizedUsername == normalized
                    && candidate.DeletedAt == null
                    && candidate.IsActive,
                cancellationToken);

        // No such account, or a password that is not even of a legal length:
        // verify against a decoy hash anyway, so the response takes as long as a
        // real wrong password does and the timing says nothing.
        if (user?.PasswordHash is null
            || !PasswordPolicy.IsAcceptable(
                password, _options.MinPasswordLength, _options.MaxPasswordLength, out _))
        {
            hashing.CheckNothing(password ?? string.Empty);
            throttle.RecordFailure(normalized);

            throw new UnauthorizedException(LoginFailedMessage);
        }

        var check = hashing.Check(user.PasswordHash, password!);

        if (check == PasswordCheck.Failed)
        {
            throttle.RecordFailure(normalized);

            throw new UnauthorizedException(LoginFailedMessage);
        }

        throttle.RecordSuccess(normalized);

        // The stored hash was made with weaker parameters than are configured
        // now (a raised iteration count). The password is right, so this is the
        // one moment it is available to make a stronger hash from.
        if (check == PasswordCheck.SucceededNeedsRehash)
        {
            user.PasswordHash = hashing.Hash(password!);
            user.UpdatedAt = clock.GetUtcNow();

            await database.SaveChangesAsync(cancellationToken);
        }

        return user;
    }

    // 23505 is Postgres' unique_violation. Checking the constraint name as well
    // keeps an unrelated unique index from being reported as a taken username.
    private static bool IsUniqueUsernameViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } violation
        && violation.ConstraintName?.Contains("normalized_username", StringComparison.Ordinal) == true;
}
