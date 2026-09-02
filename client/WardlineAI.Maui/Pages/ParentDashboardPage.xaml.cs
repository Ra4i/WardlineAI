using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Pages;

public partial class ParentDashboardPage : ContentPage
{
    public ParentDashboardPage()
    {
        InitializeComponent();
    }

    private async void OnSettingsClicked(object? sender, EventArgs e) =>
        await Shell.Current.GoToAsync($"//{ModeRoutes.Settings}");
}
