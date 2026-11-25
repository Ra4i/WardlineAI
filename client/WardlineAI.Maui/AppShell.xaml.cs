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
        DiaryPage diary,
        ProgressPage progress,
        ProblemChatPage problemChat,
        ParentChatPage parentChat,
        ParentGuidancePage parentGuidance,
        ProblemEducationPage problemEducation,
        ParentEducationPage parentEducation)
    {
        InitializeComponent();

        StartupContent.Content = startup;
        DisclaimerContent.Content = disclaimer;
        WelcomeContent.Content = welcome;
        ModeSelectionContent.Content = modeSelection;
        ProblemContent.Content = problem;
        ParentContent.Content = parent;
        ProblemDiaryContent.Content = diary;
        ProblemProgressContent.Content = progress;
        ProblemChatContent.Content = problemChat;
        ParentChatContent.Content = parentChat;
        ParentGuidanceContent.Content = parentGuidance;
        ProblemEducationContent.Content = problemEducation;
        ParentEducationContent.Content = parentEducation;

        RouteRegistrar.RegisterAll();
        RouteRegistrar.EnsureShellDeclares(this);
    }
}
