namespace WardlineAI.Api.Services.Gamification;

// Every level threshold this app awards, in one place — the same rule
// GamificationPointValues follows for points: rebalancing a level means
// editing the list here, nothing else.
//
// Thresholds are cumulative total points required to reach that level, and
// must stay sorted ascending by PointsRequired — Calculate assumes it, and
// the first entry must be (1, _, 0) so every account starts at level 1.
public static class GamificationLevels
{
    private static readonly IReadOnlyList<(int Level, string Title, int PointsRequired)> Thresholds =
    [
        (1, "Начало", 0),
        (2, "Постоянство", 30),
        (3, "Уверен напредък", 75),
        (4, "Стабилност", 150),
        (5, "Пример за вдъхновение", 300),
    ];

    // The level a given point total has reached, its title, and how many
    // more points close the gap to the next one — null at the last
    // threshold, since there is nothing further to close.
    public static GamificationLevel Calculate(int totalPoints)
    {
        var current = Thresholds[0];

        foreach (var threshold in Thresholds)
        {
            if (totalPoints < threshold.PointsRequired)
            {
                break;
            }

            current = threshold;
        }

        var next = Thresholds.FirstOrDefault(threshold => threshold.PointsRequired > totalPoints);

        // The default tuple (Level 0) is not a real threshold — every real one
        // starts at Level 1 — so a default here means "no threshold above this
        // one", i.e. already at the max level.
        int? pointsToNextLevel = next.Level == 0 ? null : next.PointsRequired - totalPoints;

        return new GamificationLevel(current.Level, current.Title, pointsToNextLevel);
    }
}

public sealed record GamificationLevel(int Level, string Title, int? PointsToNextLevel);
