namespace WardlineAI.Maui.Services.Account;

// The account card in Settings: what it says, which of its two buttons it
// offers, and the one action it can take. MAUI-free, so the rule that matters
// most here -- that an anonymous user is never offered a way out -- can be
// tested without a device.
public sealed class AccountPanel(AccountService accounts, SessionService session)
{
    public sealed record State(string Caption, bool CanSave, bool CanSignOut);

    // Anonymous until the API says otherwise. A caller that cannot reach it
    // must not be offered "Изход" on a guess: for an anonymous user the stored
    // token is the only key to their data, so signing out would lose it.
    public static State Anonymous { get; } =
        new(AccountLabels.SettingsEntryAnonymous, CanSave: true, CanSignOut: false);

    public async Task<State> ReadAsync(CancellationToken cancellationToken = default) =>
        await accounts.GetAsync(cancellationToken) is { Username: { } username }
            ? new State(AccountLabels.SettingsEntryClaimed + username, CanSave: false, CanSignOut: true)
            : Anonymous;

    // Forgets the stored token and starts the app over at its first screen,
    // where this user can log back in. Their data stays under their account.
    public async Task<string> SignOutAsync(CancellationToken cancellationToken = default)
    {
        await session.SignOutAsync(cancellationToken);

        // Back through startup rather than straight to the first screen: a new
        // anonymous session has to exist before anything can be done there.
        return $"//{AppRoutes.Startup}";
    }
}
