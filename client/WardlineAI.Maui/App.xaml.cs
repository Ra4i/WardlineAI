
namespace WardlineAI.Maui;

public partial class App : Application
{
    private readonly IServiceProvider _services;

    public App(IServiceProvider services)
    {
        InitializeComponent();

        // Dark mode is out of scope for now; see docs/design-brief.md.
        UserAppTheme = AppTheme.Light;

        // Shrink the window when the keyboard opens, so a bottom input bar stays above it.
        Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific.Application.UseWindowSoftInputModeAdjust(
            On<Microsoft.Maui.Controls.PlatformConfiguration.Android>(),
            Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific.WindowSoftInputModeAdjust.Resize);
        _services = services;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(_services.GetRequiredService<AppShell>());
        var safeMode = _services.GetRequiredService<SafeModeLifecycle>();

        // Safe Mode lives on the server; the banner and the location timer are
        // rebuilt from it at launch and nudged on every return to the app.
        window.Created += (_, _) => _ = safeMode.OnLaunchAsync();
        window.Resumed += (_, _) => _ = safeMode.OnResumeAsync();

        return window;
    }

    private void OnSosClicked(object? sender, EventArgs e) =>
        _ = AppNavigator.GoAsync(AppRoutes.Sos);
}
