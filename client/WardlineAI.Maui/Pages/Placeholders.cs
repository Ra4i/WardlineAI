using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Pages;

// One type per screen, because Shell maps a route to a Type. They are grouped
// in one file precisely because there is nothing in them: fourteen near-empty
// files would suggest fourteen places worth looking.
//
// The tab screens are instantiated per mode through a ContentTemplate in
// AppShell.xaml, so problem-chat and parent-chat are separate instances of the
// same placeholder — they diverge in TASK-018 and TASK-020.

public sealed class ChatPage : PlaceholderPage
{
    public ChatPage() : base(ScreenLabels.Chat, "TASK-018") { }
}

public sealed class DiaryPage : PlaceholderPage
{
    public DiaryPage() : base(ScreenLabels.Diary, "TASK-014") { }
}

public sealed class ProgressPage : PlaceholderPage
{
    public ProgressPage() : base(ScreenLabels.Progress, "TASK-017") { }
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

// The one screen without the floating SOS button: it is that button's
// destination, so drawing it over this page's own content helps nobody.
//
// Clearing the template is a local value and so outranks the implicit style in
// App.xaml that puts the button on every other page. The failure mode if that
// precedence ever changed is a redundant button here, never a missing one
// elsewhere — which is the right way round for a safety control.
public sealed class SosPage : PlaceholderPage
{
    public SosPage() : base(ScreenLabels.Sos, "TASK-024")
    {
        ControlTemplate = null;
    }
}

public sealed class RiskAssessmentPage : PlaceholderPage
{
    public RiskAssessmentPage() : base("Оценка на риска", "TASK-010") { }
}

public sealed class ActionPlanPage : PlaceholderPage
{
    public ActionPlanPage() : base("Първата крачка", "TASK-012") { }
}

public sealed class DiaryEntryPage : PlaceholderPage
{
    public DiaryEntryPage() : base("Запис в дневника", "TASK-014") { }
}

public sealed class EducationItemPage : PlaceholderPage
{
    public EducationItemPage() : base("Материал", "TASK-029") { }
}

public sealed class TrustedContactsPage : PlaceholderPage
{
    public TrustedContactsPage() : base("Доверени контакти", "TASK-022") { }
}

public sealed class TrustedContactConsentPage : PlaceholderPage
{
    public TrustedContactConsentPage() : base("Съгласие", "TASK-022") { }
}

public sealed class SafeModePage : PlaceholderPage
{
    public SafeModePage() : base("Безопасен режим", "TASK-023") { }
}
