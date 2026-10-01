namespace WardlineAI.Maui.Tests;

public class DashboardLayoutTests
{
    [Theory]
    [InlineData(AppMode.Problem)]
    [InlineData(AppMode.Parent)]
    [InlineData(AppMode.Friend)]
    public void The_display_order_holds_exactly_the_specified_cards(AppMode mode)
    {
        var presenter = new DashboardPresenter(mode);

        Assert.Equal(
            presenter.Cards.OrderBy(card => card.Title, StringComparer.Ordinal),
            presenter.DisplayOrder.OrderBy(card => card.Title, StringComparer.Ordinal));
    }

    [Fact]
    public void The_problem_dashboard_leads_with_the_next_step_then_progress_then_quick_links()
    {
        Assert.Equal(
            [
                "Следваща стъпка", "Серия дни", "Прогноза за риск", "Последна значка",
                "Чат", "Дневник", "Обучение", "Оценка на риска", "Режим", "SOS",
            ],
            new DashboardPresenter(AppMode.Problem).DisplayOrder.Select(card => card.Title));
    }

    [Fact]
    public void The_parent_dashboard_leads_with_the_assistant_then_status()
    {
        Assert.Equal(
            ["Асистент за родители", "Безопасен режим", "Доверен контакт", "Режим"],
            new DashboardPresenter(AppMode.Parent).DisplayOrder.Select(card => card.Title));
    }

    [Fact]
    public void The_primary_card_is_the_first_one_drawn()
    {
        Assert.All(
            new[] { AppMode.Problem, AppMode.Parent },
            mode =>
            {
                var presenter = new DashboardPresenter(mode);

                Assert.NotNull(presenter.Primary);
                Assert.Same(presenter.Primary, presenter.DisplayOrder[0]);
            });
    }

    [Fact]
    public void A_failed_card_is_drawn_before_the_primary_card_so_its_retry_is_not_buried()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.Failed();

        var first = presenter.DisplayOrder[0];

        Assert.True(first.CanRetry);
        Assert.Equal(1, presenter.DisplayOrder.Count(card => card.CanRetry));
    }

    [Fact]
    public void The_next_step_offers_to_start_the_plan_only_while_it_has_no_data()
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.ShowNextStep(null);
        Assert.Equal("Започни плана", presenter.NextStep!.CurrentActionLabel);

        presenter.ShowNextStep(new ActionPlan(
            "plan-1", "План", "active", "assessment-1", DateTimeOffset.UtcNow,
            [new ActionPlanTask("task-1", "Раздвижи се 20 минути", null, false, null)]));
        Assert.Equal("Отвори плана", presenter.NextStep.CurrentActionLabel);
    }

    [Fact]
    public void A_card_without_an_empty_action_label_keeps_its_action_when_empty()
    {
        var card = new DashboardCard("Серия дни", "Виж напредъка", AppRoutes.ActionPlan).Empty();

        Assert.Equal("Виж напредъка", card.CurrentActionLabel);
    }
}
