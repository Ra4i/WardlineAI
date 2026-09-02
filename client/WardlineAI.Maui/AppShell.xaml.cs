using WardlineAI.Maui.Pages;

namespace WardlineAI.Maui;

public partial class AppShell : Shell
{
    public AppShell(
        StartupPage startup,
        ModeSelectionPage modeSelection,
        ProblemDashboardPage problem,
        ParentDashboardPage parent,
        FriendDashboardPage friend,
        SettingsPage settings)
    {
        InitializeComponent();

        StartupContent.Content = startup;
        ModeSelectionContent.Content = modeSelection;
        ProblemContent.Content = problem;
        ParentContent.Content = parent;
        FriendContent.Content = friend;
        SettingsContent.Content = settings;
    }
}
