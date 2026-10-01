
namespace WardlineAI.Maui;

public partial class App : Application
{
    private readonly IServiceProvider _services;

    public App(IServiceProvider services)
    {
        InitializeComponent();

        // Dark mode is out of scope for now; see docs/design-brief.md.
        UserAppTheme = AppTheme.Light;
        _services = services;
    }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new(_services.GetRequiredService<AppShell>());

    private void OnSosClicked(object? sender, EventArgs e) =>
        _ = AppNavigator.GoAsync(AppRoutes.Sos);
}
