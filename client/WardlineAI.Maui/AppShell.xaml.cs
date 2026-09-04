using WardlineAI.Maui.Pages;
using WardlineAI.Maui.Services;

namespace WardlineAI.Maui;

public partial class AppShell : Shell
{
    public AppShell(
        StartupPage startup,
        ModeSelectionPage modeSelection,
        ProblemDashboardPage problem,
        ParentDashboardPage parent,
        FriendDashboardPage friend,
        DiaryPage diary)
    {
        InitializeComponent();

        StartupContent.Content = startup;
        ModeSelectionContent.Content = modeSelection;
        ProblemContent.Content = problem;
        ParentContent.Content = parent;
        FriendContent.Content = friend;
        ProblemDiaryContent.Content = diary;

        // Both halves of the route catalog, checked before the first frame:
        // every detail route has a page, and every route the catalog says the
        // shell declares is really in the XAML above. A mismatch is a dead
        // button or a crash-on-navigate later, so it is worth failing here.
        RouteRegistrar.RegisterAll();
        RouteRegistrar.EnsureShellDeclares(this);
    }
}
