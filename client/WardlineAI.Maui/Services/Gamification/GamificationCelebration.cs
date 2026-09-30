namespace WardlineAI.Maui.Services.Gamification;

public static class GamificationCelebration
{
    public static IReadOnlyList<BadgeAward> NewlyEarned(
        IReadOnlySet<string> alreadyCelebrated, IReadOnlyList<BadgeAward> current) =>
        [.. current.Where(badge => !alreadyCelebrated.Contains(badge.Code))];
}
