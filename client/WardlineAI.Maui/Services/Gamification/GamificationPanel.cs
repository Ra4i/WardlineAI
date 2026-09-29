namespace WardlineAI.Maui.Services.Gamification;

// What the Achievements screen says, in every state it can be in — the same
// arrangement as DiaryInsightsPanel and ProgressPanel, and for the same
// reason: which sentence someone sees about their own progress is logic, not
// layout, and belongs somewhere a test can reach without a device.
//
// Free of Microsoft.Maui types, like those two, so the test project links it
// in and asserts the wording without a device.
//
// Deliberately thinner than those two panels today: TASK-028 (the screen
// itself) has not read GamificationService's points or badges yet, so
// Message is always the empty-state line. When that changes, whoever wires
// real data in adds a Show(UserPoints, IReadOnlyList<BadgeAward>) here that
// sets Message to null — GamificationPage's own rendering, which already
// falls back to whatever Message holds, needs no further changes.
public sealed class GamificationPanel
{
    public string? Message { get; private set; } = GamificationLabels.EmptyState;
}
