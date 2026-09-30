
namespace WardlineAI.Maui.Tests;

public class NavigationTests
{
    [Fact]
    public void Every_route_in_the_catalog_is_reachable_by_name()
    {
        Assert.All(AppRoutes.All, route => Assert.True(AppRoutes.IsKnown(route), route));
    }

    [Fact]
    public void The_catalog_has_no_duplicate_routes()
    {
        var duplicates = AppRoutes.All
            .GroupBy(route => route, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key);

        Assert.Empty(duplicates);
    }

    [Fact]
    public void Every_route_is_a_single_lowercase_segment()
    {
        Assert.All(AppRoutes.All, route =>
        {
            Assert.False(string.IsNullOrWhiteSpace(route));
            Assert.DoesNotContain('/', route);
            Assert.DoesNotContain(' ', route);
            Assert.Equal(route.ToLowerInvariant(), route, StringComparer.Ordinal);
        });
    }

    [Fact]
    public void Every_tab_route_is_in_the_declared_set()
    {
        var declared = AppRoutes.Declared.ToHashSet(StringComparer.Ordinal);

        Assert.All(
            AppModes.All.SelectMany(mode => AppRoutes.TabsFor(mode).Select(screen => AppRoutes.Tab(mode, screen))),
            route => Assert.Contains(route, declared));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("nonexistent")]
    [InlineData("//nonexistent")]
    [InlineData("problem-guidance")]
    [InlineData("Sos")]
    [InlineData("dashboard")]
    public void An_unknown_route_is_refused_rather_than_navigated_to(string? route)
    {
        Assert.False(AppRoutes.IsKnown(route));
    }

    [Fact]
    public void The_absolute_form_of_a_route_is_still_recognised()
    {
        Assert.All(AppRoutes.All, route => Assert.True(AppRoutes.IsKnown($"//{route}")));
    }

    [Fact]
    public void A_route_with_query_parameters_is_recognised_by_its_path()
    {
        Assert.True(AppRoutes.IsKnown($"{AppRoutes.EducationItem}?id=42"));
        Assert.Equal(AppRoutes.EducationItem, AppRoutes.Normalise($"//{AppRoutes.EducationItem}?id=42"));
    }

    [Fact]
    public void A_mode_outside_the_enum_is_refused_before_it_can_produce_a_route()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AppRoutes.TabsFor((AppMode)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => Screens.ToSlug((Screen)99));
    }

    [Theory]
    [InlineData(AppMode.Problem, new[]
    {
        Screen.Dashboard, Screen.Chat, Screen.Diary, Screen.Progress, Screen.Education, Screen.Gamification,
    })]
    [InlineData(AppMode.Parent, new[]
    {
        Screen.Dashboard, Screen.Chat, Screen.Guidance, Screen.Education,
    })]
    [InlineData(AppMode.Friend, new[]
    {
        Screen.Dashboard, Screen.Guidance, Screen.Education, Screen.Chat,
    })]
    public void A_modes_tab_set_matches_the_spec(AppMode mode, Screen[] expected)
    {
        Assert.Equal(expected, AppRoutes.TabsFor(mode));
    }

    [Fact]
    public void No_two_modes_show_the_same_tab_bar()
    {
        var bars = AppModes.All.Select(AppRoutes.TabsFor).ToList();

        Assert.All(
            from a in Enumerable.Range(0, bars.Count)
            from b in Enumerable.Range(a + 1, bars.Count - a - 1)
            select (First: bars[a], Second: bars[b]),
            pair => Assert.False(pair.First.SequenceEqual(pair.Second)));
    }

    [Fact]
    public void Parent_and_friend_differ_in_order_not_membership()
    {
        var parent = AppRoutes.TabsFor(AppMode.Parent);
        var friend = AppRoutes.TabsFor(AppMode.Friend);

        Assert.True(parent.ToHashSet().SetEquals(friend));
        Assert.False(parent.SequenceEqual(friend));

        Assert.Empty(
            AppRoutes.TabsFor(AppMode.Parent)
                .Select(screen => AppRoutes.Tab(AppMode.Parent, screen))
                .Intersect(friend.Select(screen => AppRoutes.Tab(AppMode.Friend, screen)), StringComparer.Ordinal));
    }

    [Fact]
    public void Problem_mode_offers_screens_no_other_mode_does()
    {
        var others = AppModes.All
            .Where(mode => mode != AppMode.Problem)
            .SelectMany(AppRoutes.TabsFor)
            .ToHashSet();

        Assert.Equal(
            [Screen.Diary, Screen.Progress, Screen.Gamification],
            AppRoutes.TabsFor(AppMode.Problem).Where(screen => !others.Contains(screen)));
    }

    [Fact]
    public void Every_mode_opens_on_its_own_dashboard()
    {
        Assert.All(AppModes.All, mode =>
        {
            Assert.Equal(Screen.Dashboard, AppRoutes.TabsFor(mode)[0]);
            Assert.Equal(AppRoutes.Tab(mode, Screen.Dashboard), AppRoutes.For(mode));
        });
    }

    [Fact]
    public void No_mode_offers_more_screens_than_the_shell_can_show()
    {
        Assert.All(AppModes.All, mode => Assert.InRange(AppRoutes.TabsFor(mode).Count, 1, 6));
    }

    [Fact]
    public void Sos_is_a_pushed_route_not_a_tab_in_any_mode()
    {
        Assert.Contains(AppRoutes.Sos, AppRoutes.Detail);
        Assert.DoesNotContain(AppRoutes.Sos, AppRoutes.Declared);

        Assert.All(
            AppModes.All.SelectMany(AppRoutes.TabsFor),
            screen => Assert.NotEqual(AppRoutes.Sos, Screens.ToSlug(screen)));
    }

    [Fact]
    public void Sos_is_reachable_from_every_mode_without_returning_home()
    {
        Assert.DoesNotContain('/', AppRoutes.Sos);
        Assert.True(AppRoutes.IsKnown(AppRoutes.Sos));

        Assert.All(
            AppModes.All.SelectMany(mode => AppRoutes.TabsFor(mode).Select(screen => AppRoutes.Tab(mode, screen))),
            _ => Assert.True(AppRoutes.IsKnown(AppRoutes.Sos)));
    }

    [Fact]
    public void Every_screen_has_its_own_label()
    {
        var labels = Screens.All.Select(ScreenLabels.For).ToList();

        Assert.Equal(labels.Count, labels.Distinct(StringComparer.Ordinal).Count());
        Assert.All(labels, label => Assert.False(string.IsNullOrWhiteSpace(label)));
    }

    [Fact]
    public void Screens_all_lists_every_member_of_the_enum()
    {
        Assert.Equal(Enum.GetValues<Screen>().Order(), Screens.All.Order());
    }

    [Fact]
    public void A_complete_registration_is_reported_as_complete()
    {
        Assert.Empty(AppRoutes.MissingFrom(AppRoutes.Detail, AppRoutes.Detail));
        Assert.Empty(AppRoutes.MissingFrom(AppRoutes.All, AppRoutes.Declared));
    }

    [Fact]
    public void A_route_left_unregistered_is_named()
    {
        var forgotten = AppRoutes.Detail.Where(route => route != AppRoutes.Sos);

        Assert.Equal([AppRoutes.Sos], AppRoutes.MissingFrom(forgotten, AppRoutes.Detail));
    }

    [Fact]
    public void Registering_extra_routes_does_not_hide_a_missing_one()
    {
        var registered = new[] { "something-nobody-asked-for" };

        Assert.Equal(AppRoutes.Detail, AppRoutes.MissingFrom(registered, AppRoutes.Detail));
    }
}
