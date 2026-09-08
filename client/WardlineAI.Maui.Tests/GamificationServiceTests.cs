namespace WardlineAI.Maui.Tests;

public class GamificationServiceTests
{
    [Fact]
    public async Task A_fresh_account_reads_zero_points_and_no_badges()
    {
        var (_, services) = await SignedInAsync();

        var points = await services.Gamification.GetPointsAsync();
        var badges = await services.Gamification.GetBadgesAsync();

        Assert.Equal(0, points.TotalPoints);
        Assert.Empty(badges);
    }

    [Fact]
    public async Task Points_and_badges_reflect_whatever_the_server_holds()
    {
        var (harness, services) = await SignedInAsync();
        harness.Api.Points = new UserPoints(35, 1);
        harness.Api.Badges = [new BadgeAward("first_journal_entry", "First Steps", null, null, DateTimeOffset.UtcNow)];

        var points = await services.Gamification.GetPointsAsync();
        var badges = await services.Gamification.GetBadgesAsync();

        Assert.Equal(35, points.TotalPoints);
        Assert.Equal("first_journal_entry", Assert.Single(badges).Code);
    }

    private static async Task<(ClientHarness Harness, ClientHarness.Services Services)> SignedInAsync()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        return (harness, services);
    }
}
