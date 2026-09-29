namespace WardlineAI.Maui.Services.Guidance;

// The Guidance screen's wording (TASK-029), in Bulgarian like the rest of
// the UI. Same arrangement as GamificationLabels: one source, asserted by a
// test where the wording is logic rather than layout.
public static class GuidanceLabels
{
    public const string Title = "Насоки";

    // Shown while there is nothing else to say — see GuidancePanel.
    public const string EmptyState =
        "Още няма данни. Тук ще намериш съвети как да помогнеш на близък.";
}
