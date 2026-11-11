using WardlineAI.Maui.Pages.Chat;

namespace WardlineAI.Maui;

public partial class AppShell : Shell
{
    public AppShell(
        StartupPage startup,
        DisclaimerPage disclaimer,
        WelcomePage welcome,
        ModeSelectionPage modeSelection,
        ProblemDashboardPage problem,
        ParentDashboardPage parent,
        FriendDashboardPage friend,
        DiaryPage diary,
        ProgressPage progress,
        ProblemChatPage problemChat,
        ParentChatPage parentChat,
        ParentGuidancePage parentGuidance,
        ProblemEducationPage problemEducation,
        ParentEducationPage parentEducation,
        FriendEducationPage friendEducation)
    {
        InitializeComponent();

        StartupContent.Content = startup;
        DisclaimerContent.Content = disclaimer;
        WelcomeContent.Content = welcome;
        ModeSelectionContent.Content = modeSelection;
        ProblemContent.Content = problem;
        ParentContent.Content = parent;
        FriendContent.Content = friend;
        ProblemDiaryContent.Content = diary;
        ProblemProgressContent.Content = progress;
        ProblemChatContent.Content = problemChat;
        ParentChatContent.Content = parentChat;
        ParentGuidanceContent.Content = parentGuidance;
        ProblemEducationContent.Content = problemEducation;
        ParentEducationContent.Content = parentEducation;
        FriendEducationContent.Content = friendEducation;

        RouteRegistrar.RegisterAll();
        RouteRegistrar.EnsureShellDeclares(this);
    }
}
