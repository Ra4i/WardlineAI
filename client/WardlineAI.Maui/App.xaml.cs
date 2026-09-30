
namespace WardlineAI.Maui;

public partial class App : Application
{
    private readonly IServiceProvider _services;

    public App(IServiceProvider services)
    {
        InitializeComponent();
        _services = services;
    }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new(_services.GetRequiredService<AppShell>());

    private void OnSosClicked(object? sender, EventArgs e) =>
        _ = AppNavigator.GoAsync(AppRoutes.Sos);
}
