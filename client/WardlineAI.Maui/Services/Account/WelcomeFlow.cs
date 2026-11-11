namespace WardlineAI.Maui.Services.Account;

// The first screen's three choices, as the routes they lead to. MAUI-free, so
// what each choice does can be tested without a device; WelcomePage itself does
// nothing but call these and navigate.
//
// None of the three is mandatory and none of them is a dead end. The anonymous
// session was already created silently at launch, which is why "Продължи
// анонимно" has nothing to do but carry on.
public sealed class WelcomeFlow(StartupRouter router)
{
    // "Създай акаунт": the same claim form Settings opens, told by a query flag
    // that it was opened on the way in, so that a saved account carries on into
    // the app rather than stopping at a confirmation.
    public string CreateAccountRoute => AppRoutes.SaveAccountOnTheWayIn;

    // "Вход": the same login screen as before, unchanged.
    public string LoginRoute => AppRoutes.Login;

    // "Продължи анонимно": today's flow. The session the app is holding is the
    // anonymous one, so this is only a question of where to go next.
    public Task<string> ContinueAnonymouslyAsync(CancellationToken cancellationToken = default) =>
        router.ResolveAfterWelcomeAsync(cancellationToken);
}
