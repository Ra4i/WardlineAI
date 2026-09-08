namespace WardlineAI.Api.Tests;

// TASK-028's own verification line: level calculation at every threshold
// boundary, including the max level. Pure logic, no database — the same
// arrangement AesGcmEncryptionServiceTests uses for a class with no DbContext
// to wire up.
public class GamificationLevelsTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(29, 1)]
    [InlineData(30, 2)]
    [InlineData(74, 2)]
    [InlineData(75, 3)]
    [InlineData(149, 3)]
    [InlineData(150, 4)]
    [InlineData(299, 4)]
    [InlineData(300, 5)]
    [InlineData(10_000, 5)]
    public void Calculates_the_level_for_a_point_total(int totalPoints, int expectedLevel)
    {
        var result = GamificationLevels.Calculate(totalPoints);

        Assert.Equal(expectedLevel, result.Level);
    }

    [Fact]
    public void A_fresh_account_is_level_one_with_points_to_the_next_threshold()
    {
        var result = GamificationLevels.Calculate(0);

        Assert.Equal(1, result.Level);
        Assert.Equal(30, result.PointsToNextLevel);
    }

    [Theory]
    [InlineData(0, 30)]
    [InlineData(29, 1)]
    [InlineData(30, 45)]
    [InlineData(74, 1)]
    [InlineData(150, 150)]
    public void Reports_the_points_remaining_to_the_next_level(int totalPoints, int expectedPointsToNext)
    {
        var result = GamificationLevels.Calculate(totalPoints);

        Assert.Equal(expectedPointsToNext, result.PointsToNextLevel);
    }

    // The max level has nothing further to close — a progress bar reading
    // this must see "done", not divide by a gap that no longer exists.
    [Fact]
    public void The_max_level_has_no_points_to_next_level()
    {
        var atThreshold = GamificationLevels.Calculate(300);
        var wellPastIt = GamificationLevels.Calculate(1_000_000);

        Assert.Equal(5, atThreshold.Level);
        Assert.Null(atThreshold.PointsToNextLevel);

        Assert.Equal(5, wellPastIt.Level);
        Assert.Null(wellPastIt.PointsToNextLevel);
    }

    [Fact]
    public void Every_level_has_a_title()
    {
        foreach (var points in new[] { 0, 30, 75, 150, 300 })
        {
            var result = GamificationLevels.Calculate(points);

            Assert.False(string.IsNullOrWhiteSpace(result.Title));
        }
    }
}
