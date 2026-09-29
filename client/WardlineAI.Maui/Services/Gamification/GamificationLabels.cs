namespace WardlineAI.Maui.Services.Gamification;

// The Achievements screen's wording, in Bulgarian like the rest of the UI.
// Same arrangement as ChatLabels and DiaryLabels: one source, asserted by a
// test where the wording is logic rather than layout.
public static class GamificationLabels
{
    public const string Title = "Постижения";

    // Shown while there is nothing else to say — see GamificationPanel. This
    // screen (TASK-028) has no content of its own yet, even though the data
    // behind it (TASK-026's points and badges, already read by
    // GamificationService and already shown on the dashboard) does exist.
    public const string EmptyState =
        "Още няма данни. Значки и точки ще се появят тук, когато започнеш да използваш дневника и задачите.";
}
