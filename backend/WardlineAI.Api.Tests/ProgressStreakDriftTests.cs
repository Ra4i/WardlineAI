using WardlineAI.Maui.Services.Progress;
using ClientSnapshot = WardlineAI.Maui.Services.Progress.ProgressSnapshot;

namespace WardlineAI.Api.Tests;

// The days-without-use streak is computed twice: by the client for the
// dashboard (ProgressCalculations.StreakDays, linked in as source) and by the
// backend for the chat context (ProgressStreak). The same days must give the
// same streak, or the assistant would contradict the screen.
public class ProgressStreakDriftTests
{
    private static readonly DateOnly Today = new(2026, 10, 25);

    public static TheoryData<string, (int DaysAgo, bool? Used)[]> Fixtures => new()
    {
        { "no snapshots", [] },
        { "one clean day", [(0, false)] },
        { "one used day", [(0, true)] },
        { "one unanswered day", [(0, null)] },
        { "a clean week", [(0, false), (1, false), (2, false), (3, false), (4, false), (5, false), (6, false)] },
        { "used three days ago", [(0, false), (1, false), (2, false), (3, true), (4, false)] },
        { "used on the latest day", [(0, true), (1, false), (2, false)] },
        { "a missing day breaks it", [(0, false), (1, false), (3, false), (4, false)] },
        { "an unanswered day breaks it", [(0, false), (1, null), (2, false)] },
        { "latest snapshot is yesterday", [(1, false), (2, false), (3, true)] },
        { "out of order", [(2, false), (0, false), (1, false), (5, true)] },
        { "thirty clean days", [.. Enumerable.Range(0, 30).Select(day => (day, (bool?)false))] },
    };

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void The_backend_streak_matches_the_dashboards(string fixture, (int DaysAgo, bool? Used)[] days)
    {
        var client = ProgressCalculations.StreakDays(
            [.. days.Select(day => new ClientSnapshot(Today.AddDays(-day.DaysAgo), null, null, day.Used, null, null, null, null))]);

        var backend = ProgressStreak.DaysWithoutUse([.. days.Select(day => (Today.AddDays(-day.DaysAgo), day.Used))]);

        Assert.True(client == backend, $"{fixture}: client {client}, backend {backend}");
    }

    [Fact]
    public void The_fixtures_cover_both_a_broken_and_an_unbroken_streak()
    {
        Assert.Equal(7, ProgressStreak.DaysWithoutUse([.. Enumerable.Range(0, 7).Select(day => (Today.AddDays(-day), (bool?)false))]));
        Assert.Equal(3, ProgressStreak.DaysWithoutUse([(Today, false), (Today.AddDays(-1), false), (Today.AddDays(-2), false), (Today.AddDays(-3), true)]));
    }
}
