namespace WardlineAI.Maui.Services.Gamification;

// Which of the badges GET /gamification/badges just returned are ones this
// device has never shown a celebration for. Pulled out as its own pure
// function, the same reasoning TrustedContactsFlow uses for its one rule: a
// dashboard-load side effect this small should be checkable without a
// device.
public static class GamificationCelebration
{
    public static IReadOnlyList<BadgeAward> NewlyEarned(
        IReadOnlySet<string> alreadyCelebrated, IReadOnlyList<BadgeAward> current) =>
        [.. current.Where(badge => !alreadyCelebrated.Contains(badge.Code))];
}
