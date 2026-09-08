
namespace WardlineAI.Maui.Pages;

// One type per screen, because Shell maps a route to a Type. They are grouped
// in one file precisely because there is nothing in them: fourteen near-empty
// files would suggest fourteen places worth looking.
//
// The tab screens are instantiated per mode through a ContentTemplate in
// AppShell.xaml. This ChatPage placeholder is friend-chat's own — problem-chat
// and parent-chat moved to the real, DI-constructed WardlineAI.Maui.Pages.Chat
// pages in TASK-018 and TASK-020.

public sealed class ChatPage : PlaceholderPage
{
    public ChatPage() : base(ScreenLabels.Chat, "TASK-018") { }
}

public sealed class EducationPage : PlaceholderPage
{
    public EducationPage() : base(ScreenLabels.Education, "TASK-029") { }
}

public sealed class GamificationPage : PlaceholderPage
{
    public GamificationPage() : base(ScreenLabels.Gamification, "TASK-028") { }
}

public sealed class GuidancePage : PlaceholderPage
{
    public GuidancePage() : base(ScreenLabels.Guidance, "TASK-029") { }
}

public sealed class DiaryEntryPage : PlaceholderPage
{
    public DiaryEntryPage() : base("Запис в дневника", "TASK-014") { }
}

public sealed class EducationItemPage : PlaceholderPage
{
    public EducationItemPage() : base("Материал", "TASK-029") { }
}
