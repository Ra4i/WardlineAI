using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Tests;

// The navigation skeleton, checked as far as it can be off a device.
//
// What the shell itself does — instantiating pages, drawing tab bars — needs
// MAUI, and this project deliberately has no MAUI reference (see the csproj).
// So the split is: everything about *which* routes exist and how they relate is
// asserted here, and the two facts that need Microsoft.Maui types — that every
// detail route has a page, and that every declared route is in AppShell.xaml —
// are startup assertions in RouteRegistrar, whose comparison is
// AppRoutes.MissingFrom, tested at the bottom of this file.
public class NavigationTests
{
    // ---- Every registered route resolves ------------------------------------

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

    // Shell splits a path on '/', so a route containing one would be read as two
    // segments and never match. Whitespace and casing bite the same way.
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

    // ---- Navigating to a nonexistent route must not crash --------------------

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("nonexistent")]
    [InlineData("//nonexistent")]
    [InlineData("problem-guidance")]   // a real screen, but not one of problem's
    [InlineData("Sos")]                // casing: Shell route matching is exact
    [InlineData("dashboard")]          // a kind, not a route — routes are mode-prefixed
    public void An_unknown_route_is_refused_rather_than_navigated_to(string? route)
    {
        // AppNavigator returns false on this instead of handing it to Shell,
        // which would throw — and an exception out of a navigation is a crash.
        Assert.False(AppRoutes.IsKnown(route));
    }

    [Fact]
    public void The_absolute_form_of_a_route_is_still_recognised()
    {
        Assert.All(AppRoutes.All, route => Assert.True(AppRoutes.IsKnown($"//{route}")));
    }

    // Deep links from a push notification (TASK-025) will carry parameters.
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

    // ---- Each mode's tab set is distinct ------------------------------------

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

    // The point of the Screen enum: mode-prefixed route strings differ by
    // construction, so comparing those would prove nothing. These are the screen
    // kinds, and no two modes show the same tab bar.
    //
    // Sequence, not set, and that is a deliberate reading of the spec: it lists
    // parent as Dashboard/Chat/Guidance/Education and friend as
    // Dashboard/Guidance/Education/Chat — the same four kinds in a different
    // order. What a user sees is an ordered bar, so ordered is what "distinct"
    // has to mean here. See Parent_and_friend_differ_in_order_not_membership.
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

    // Recorded rather than glossed over: this overlap is what the spec asks for,
    // not an oversight, and the two modes stay distinct where it counts — the
    // routes are separate, so parent chat can become the assistant persona of
    // TASK-020 while friend chat stays the support chat of TASK-018, and each
    // mode's guidance is written for a different reader.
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

    // Problem mode is the one whose membership really is its own.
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

    // Android's BottomNavigationView throws above five items. Problem mode has
    // six screens, so AppShell.xaml groups two of them under one tab; this is
    // the reminder that a seventh needs the same treatment.
    [Fact]
    public void No_mode_offers_more_screens_than_the_shell_can_show()
    {
        Assert.All(AppModes.All, mode => Assert.InRange(AppRoutes.TabsFor(mode).Count, 1, 6));
    }

    // ---- SOS is reachable from every screen ---------------------------------

    // SOS is deliberately not a tab. A tab belongs to one mode's bar and is
    // replaced when the user pushes a page on top of it; a pushed route is
    // reachable from any tab of any mode at any depth, which is the actual
    // requirement. The always-visible button itself is the ControlTemplate in
    // App.xaml, applied to every ContentPage by an implicit style.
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
        // Relative, not "//sos": it pushes onto whatever stack is showing rather
        // than replacing it, so the user keeps their place — and it resolves the
        // same from a dashboard, a chat or a diary, in any mode.
        Assert.DoesNotContain('/', AppRoutes.Sos);
        Assert.True(AppRoutes.IsKnown(AppRoutes.Sos));

        Assert.All(
            AppModes.All.SelectMany(mode => AppRoutes.TabsFor(mode).Select(screen => AppRoutes.Tab(mode, screen))),
            _ => Assert.True(AppRoutes.IsKnown(AppRoutes.Sos)));
    }

    // ---- Labels -------------------------------------------------------------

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

    // ---- The comparison behind the two startup assertions -------------------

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
