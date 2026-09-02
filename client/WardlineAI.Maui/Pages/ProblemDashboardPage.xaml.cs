using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Pages;

public partial class ProblemDashboardPage : ContentPage
{
    public ProblemDashboardPage()
    {
        InitializeComponent();
    }

    private async void OnSettingsClicked(object? sender, EventArgs e) =>
        await Shell.Current.GoToAsync($"//{ModeRoutes.Settings}");
}
