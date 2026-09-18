using WardlineAI.Maui.Pages.Chat;

namespace WardlineAI.Maui;

public partial class AppShell : Shell
{
    public AppShell(
        StartupPage startup,
        DisclaimerPage disclaimer,
        ModeSelectionPage modeSelection,
        ProblemDashboardPage problem,
        ParentDashboardPage parent,
        FriendDashboardPage friend,
        DiaryPage diary,
        ProgressPage progress,
        ProblemChatPage problemChat,
        ParentChatPage parentChat,
        ProblemEducationPage problemEducation,
        ParentEducationPage parentEducation,
        FriendEducationPage friendEducation)
    {
        InitializeComponent();

        StartupContent.Content = startup;
        DisclaimerContent.Content = disclaimer;
        ModeSelectionContent.Content = modeSelection;
        ProblemContent.Content = problem;
        ParentContent.Content = parent;
        FriendContent.Content = friend;
        ProblemDiaryContent.Content = diary;
        ProblemProgressContent.Content = progress;
        ProblemChatContent.Content = problemChat;
        ParentChatContent.Content = parentChat;
        ProblemEducationContent.Content = problemEducation;
        ParentEducationContent.Content = parentEducation;
        FriendEducationContent.Content = friendEducation;

        // Both halves of the route catalog, checked before the first frame:
        // every detail route has a page, and every route the catalog says the
        // shell declares is really in the XAML above. A mismatch is a dead
        // button or a crash-on-navigate later, so it is worth failing here.
        RouteRegistrar.RegisterAll();
        RouteRegistrar.EnsureShellDeclares(this);
    }
}
