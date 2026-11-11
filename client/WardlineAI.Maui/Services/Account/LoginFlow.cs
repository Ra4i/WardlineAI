namespace WardlineAI.Maui.Services.Account;

// What the login screen does when its button is pressed, with no MAUI in it so
// that both answers -- a route to leave by, or a message to stay with -- can be
// tested without a device.
public sealed class LoginFlow(AccountService accounts, StartupRouter router)
{
    // Exactly one of the two is set. A Route means the token has been replaced
    // and the screen should leave; an Error means the screen stays where it is
    // with the session it arrived with.
    public sealed record Outcome(string? Route, string? Error);

    public async Task<Outcome> SubmitAsync(
        string? username, string? password, CancellationToken cancellationToken = default)
    {
        var result = await accounts.LoginAsync(username, password, cancellationToken);

        if (!result.Succeeded)
        {
            // The one generic message, whatever actually went wrong, and no
            // navigation: a mistyped password must not move anybody anywhere.
            return new Outcome(null, result.Error);
        }

        try
        {
            // The account's own data decides where to go: its mode, from the
            // API, rather than whatever this device was showing a moment ago.
            return new Outcome(await router.ResolveAfterWelcomeAsync(cancellationToken), null);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The login itself worked and the new token is stored; only finding
            // out where to go failed, so the screen says so and stays put.
            return new Outcome(null, AccountLabels.ConnectionFailed);
        }
    }

    // "Продължи без акаунт", for when going back is not possible.
    public Task<string> ContinueAnonymouslyAsync(CancellationToken cancellationToken = default) =>
        router.ResolveAfterWelcomeAsync(cancellationToken);
}
