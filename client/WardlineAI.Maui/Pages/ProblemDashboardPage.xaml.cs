using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Pages;

public partial class ProblemDashboardPage : ContentPage
{
    public ProblemDashboardPage()
    {
        InitializeComponent();
    }

    // Pushed rather than navigated to absolutely, so Back returns to the tab
    // the user came from instead of unwinding to the dashboard.
    private async void OnSettingsClicked(object? sender, EventArgs e) =>
        await AppNavigator.GoAsync(AppRoutes.Settings);
}
