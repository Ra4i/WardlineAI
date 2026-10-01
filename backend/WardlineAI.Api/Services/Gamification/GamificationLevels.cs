namespace WardlineAI.Api.Services.Gamification;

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

        int? pointsToNextLevel = next.Level == 0 ? null : next.PointsRequired - totalPoints;

        return new GamificationLevel(current.Level, current.Title, pointsToNextLevel);
    }
}

public sealed record GamificationLevel(int Level, string Title, int? PointsToNextLevel);
