namespace WardlineAI.Api.Tests;

// TASK-027's own verification line: assignment variety. Pure logic, no
// database — the same arrangement GamificationLevelsTests uses for a class
// with no DbContext to wire up.
public class ChallengeSelectionTests
{
    private static ChallengeTemplate Template(string code) => new()
    {
        Id = Guid.NewGuid(),
        Code = code,
        Title = code,
        CompletionEvent = ChallengeEventType.DiaryEntryLogged,
        RequiredCount = 1,
        IsActive = true,
    };

    [Fact]
    public void Picks_up_to_the_requested_count()
    {
        var active = Enumerable.Range(0, 5).Select(i => Template($"t{i}")).ToList();

        var selected = ChallengeSelection.Select(active, [], new Random(1), count: 3);

        Assert.Equal(3, selected.Count);
    }

    [Fact]
    public void Never_selects_more_than_the_active_library_holds()
    {
        var active = new List<ChallengeTemplate> { Template("only-one") };

        var selected = ChallengeSelection.Select(active, [], new Random(1), count: 3);

        Assert.Single(selected);
    }

    [Fact]
    public void An_empty_library_selects_nothing()
    {
        var selected = ChallengeSelection.Select([], [], new Random(1), count: 3);

        Assert.Empty(selected);
    }

    [Fact]
    public void Excluded_templates_are_never_selected_when_enough_others_exist()
    {
        var active = Enumerable.Range(0, 5).Select(i => Template($"t{i}")).ToList();
        var excluded = active.Take(3).Select(t => t.Id).ToHashSet();

        var selected = ChallengeSelection.Select(active, excluded, new Random(7), count: 3);

        Assert.DoesNotContain(selected, template => excluded.Contains(template.Id));
    }

    // The library has fewer templates than a day's exclusion leaves
    // available — falling back to the full library beats a short or empty
    // card.
    [Fact]
    public void Falls_back_to_the_full_library_when_exclusion_would_leave_nothing()
    {
        var active = Enumerable.Range(0, 3).Select(i => Template($"t{i}")).ToList();
        var excludeEverything = active.Select(t => t.Id).ToHashSet();

        var selected = ChallengeSelection.Select(active, excludeEverything, new Random(3), count: 3);

        Assert.Equal(3, selected.Count);
    }

    // A simulated week: every day's picks must share nothing with the
    // immediately preceding day's, as long as the library is large enough to
    // make that possible — which five templates and a pick of three always
    // is (at least two templates remain excluded from the prior day's three).
    [Fact]
    public void A_simulated_week_never_repeats_the_immediately_preceding_days_picks()
    {
        var library = Enumerable.Range(0, 5).Select(i => Template($"t{i}")).ToList();
        var random = new Random(42);

        IReadOnlyList<ChallengeTemplate> previousDay = [];

        for (var day = 0; day < 7; day++)
        {
            var excludeIds = previousDay.Select(template => template.Id).ToHashSet();
            var today = ChallengeSelection.Select(library, excludeIds, random, count: 3);

            Assert.NotEmpty(today);
            Assert.DoesNotContain(today, template => excludeIds.Contains(template.Id));

            previousDay = today;
        }
    }
}
