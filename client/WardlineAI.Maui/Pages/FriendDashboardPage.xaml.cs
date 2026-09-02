using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Pages;

public partial class FriendDashboardPage : ContentPage
{
    public FriendDashboardPage()
    {
        InitializeComponent();
    }

    private async void OnSettingsClicked(object? sender, EventArgs e) =>
        await Shell.Current.GoToAsync($"//{ModeRoutes.Settings}");
}
