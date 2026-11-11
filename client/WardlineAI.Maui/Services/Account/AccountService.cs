using System.Net;
using System.Net.Http.Json;
using WardlineAI.Maui.Services.Session;

namespace WardlineAI.Maui.Services.Account;

public enum AccountOutcome
{
    Ok,

    // The form itself is wrong, or the API refused it as wrong. Carries a
    // message naming the rule.
    Invalid,

    UsernameTaken,

    AlreadyClaimed,

    TooManyAttempts,

    // The one answer to every failed login.
    LoginRejected,

    // Could not reach the API, or it answered with something unexpected.
    Unreachable,
}

public sealed record AccountResult(AccountOutcome Outcome, string? Username = null, string? Message = null)
{
    public bool Succeeded => Outcome == AccountOutcome.Ok;

    public string? Error => Outcome switch
    {
        AccountOutcome.Ok => null,
        AccountOutcome.Invalid => Message ?? AccountLabels.UsernameRequired,
        AccountOutcome.UsernameTaken => AccountLabels.UsernameTaken,
        AccountOutcome.AlreadyClaimed => AccountLabels.AlreadyHasAccount,
        AccountOutcome.TooManyAttempts => AccountLabels.TooManyAttempts,
        AccountOutcome.LoginRejected => AccountLabels.LoginFailed,
        _ => AccountLabels.ConnectionFailed,
    };
}

// The optional half of the session. Nothing here runs for a user who stays
// anonymous, and nothing here can leave them without a session: a failed login
// leaves the anonymous one they arrived with exactly as it was.
public sealed class AccountService(WardlineApiClient api, AccountClient client, SessionService session)
{
    public async Task<AccountResponse?> GetAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await api.Http.GetFromJsonAsync<AccountResponse>("/account", cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return null;
        }
    }

    // Attaches a username and password to the session the app already holds.
    // The token does not change and neither does the user id, so there is
    // nothing to reload afterwards.
    public async Task<AccountResult> ClaimAsync(
        string? username, string? password, string? passwordAgain, CancellationToken cancellationToken = default)
    {
        if (AccountPolicy.Explain(AccountPolicy.CheckUsername(username)) is { } usernameProblem)
        {
            return new AccountResult(AccountOutcome.Invalid, Message: usernameProblem);
        }

        if (AccountPolicy.Explain(AccountPolicy.CheckPassword(password)) is { } passwordProblem)
        {
            return new AccountResult(AccountOutcome.Invalid, Message: passwordProblem);
        }

        // Only here, not on the server: a confirmation field is a typing aid,
        // and with no password reset a typo in the one password someone has is
        // worth catching before it is stored.
        if (passwordAgain is not null && !string.Equals(password, passwordAgain, StringComparison.Ordinal))
        {
            return new AccountResult(AccountOutcome.Invalid, Message: AccountLabels.PasswordsDoNotMatch);
        }

        HttpResponseMessage response;

        try
        {
            response = await api.Http.PostAsJsonAsync(
                "/account/claim",
                new { username = AccountPolicy.Display(username!), password },
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new AccountResult(AccountOutcome.Unreachable);
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                var account = await ReadAsync<AccountResponse>(response, cancellationToken);

                return account is null
                    ? new AccountResult(AccountOutcome.Unreachable)
                    : new AccountResult(AccountOutcome.Ok, account.Username);
            }

            return response.StatusCode switch
            {
                // Two different 409s with different advice, told apart by the
                // body's code rather than by its wording.
                HttpStatusCode.Conflict => await ConflictAsync(response, cancellationToken),
                HttpStatusCode.BadRequest => new AccountResult(
                    AccountOutcome.Invalid,
                    Message: await MessageAsync(response, cancellationToken) ?? AccountLabels.UsernameCharacters),
                HttpStatusCode.TooManyRequests => new AccountResult(AccountOutcome.TooManyAttempts),
                _ => new AccountResult(AccountOutcome.Unreachable),
            };
        }
    }

    // Replaces the stored token with one for the account that was logged into.
    // On any failure the token the app already had is left in place, so a
    // mistyped password cannot strand someone outside their own anonymous data.
    public async Task<AccountResult> LoginAsync(
        string? username, string? password, CancellationToken cancellationToken = default)
    {
        // Not pre-validated against the policy: an impossible username has to
        // reach the API and come back as the same generic failure as a merely
        // unknown one, or this screen would be a better oracle than the API is.
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            return new AccountResult(AccountOutcome.LoginRejected);
        }

        HttpResponseMessage response;

        try
        {
            response = await client.LoginAsync(
                AccountPolicy.Display(username), password, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new AccountResult(AccountOutcome.Unreachable);
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.Unauthorized)
            {
                return new AccountResult(AccountOutcome.LoginRejected);
            }

            if (response.StatusCode is HttpStatusCode.TooManyRequests)
            {
                return new AccountResult(AccountOutcome.TooManyAttempts);
            }

            if (!response.IsSuccessStatusCode)
            {
                return new AccountResult(AccountOutcome.Unreachable);
            }

            var issued = await ReadAsync<SessionResponse>(response, cancellationToken);

            if (issued is null)
            {
                return new AccountResult(AccountOutcome.Unreachable);
            }

            await session.AdoptAsync(issued, cancellationToken);

            return new AccountResult(AccountOutcome.Ok);
        }
    }

    // The API's code for "this account already has credentials", as opposed to
    // "somebody else has that name". Both are 409s.
    private const string CredentialsAlreadySetCode = "credentials_already_set";

    private static async Task<AccountResult> ConflictAsync(
        HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var error = await ErrorAsync(response, cancellationToken);

        return string.Equals(error?.Code, CredentialsAlreadySetCode, StringComparison.Ordinal)
            ? new AccountResult(AccountOutcome.AlreadyClaimed)
            : new AccountResult(AccountOutcome.UsernameTaken);
    }

    private static async Task<string?> MessageAsync(
        HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var error = await ErrorAsync(response, cancellationToken);

        return string.IsNullOrWhiteSpace(error?.Message) ? null : error.Message;
    }

    private static async Task<ApiErrorBody?> ErrorAsync(
        HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return (await response.Content.ReadFromJsonAsync<ApiErrorEnvelope>(cancellationToken))?.Error;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return null;
        }
    }

    private static async Task<T?> ReadAsync<T>(
        HttpResponseMessage response, CancellationToken cancellationToken) where T : class
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return null;
        }
    }

    private sealed class ApiErrorEnvelope
    {
        public ApiErrorBody? Error { get; init; }
    }

    private sealed class ApiErrorBody
    {
        public string? Code { get; init; }

        public string? Message { get; init; }
    }
}
