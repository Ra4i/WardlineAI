namespace WardlineAI.Maui.Tests;

public class GamificationCelebrationTests
{
    [Fact]
    public void A_badge_never_seen_before_is_newly_earned()
    {
        var badge = new BadgeAward("first_journal_entry", "First Steps", null, null, DateTimeOffset.UtcNow);

        var result = GamificationCelebration.NewlyEarned(new HashSet<string>(), [badge]);

        Assert.Equal([badge], result);
    }

    [Fact]
    public void A_badge_already_celebrated_is_not_shown_again()
    {
        var badge = new BadgeAward("first_journal_entry", "First Steps", null, null, DateTimeOffset.UtcNow);

        var result = GamificationCelebration.NewlyEarned(
            new HashSet<string> { "first_journal_entry" }, [badge]);

        Assert.Empty(result);
    }

    [Fact]
    public void Only_the_uncelebrated_ones_come_back_from_a_mixed_set()
    {
        var seen = new BadgeAward("first_journal_entry", "First Steps", null, null, DateTimeOffset.UtcNow);
        var newOne = new BadgeAward("trusted_circle", "Trusted Circle", null, null, DateTimeOffset.UtcNow);

        var result = GamificationCelebration.NewlyEarned(
            new HashSet<string> { "first_journal_entry" }, [seen, newOne]);

        Assert.Equal([newOne], result);
    }

    [Fact]
    public void No_badges_at_all_is_nothing_to_celebrate()
    {
        Assert.Empty(GamificationCelebration.NewlyEarned(new HashSet<string>(), []));
    }
}
