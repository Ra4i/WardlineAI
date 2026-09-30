
namespace WardlineAI.Maui.Pages.ActionPlan;

using ActionPlanModel = WardlineAI.Maui.Services.ActionPlan.ActionPlan;

public sealed class ActionPlanPage : ContentPage
{
    private readonly ActionPlanService _plans;
    private readonly VerticalStackLayout _body = new() { Spacing = 16 };

    private readonly HashSet<string> _togglingTaskIds = [];

    private ActionPlanModel? _plan;
    private bool _busy;

    public ActionPlanPage(ActionPlanService plans)
    {
        _plans = plans;

        Title = "Първата крачка";
        Shell.SetNavBarIsVisible(this, true);

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(24, 24, 24, 112),
                Children = { _body },
            },
        };

        ShowLoading();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        ShowLoading();

        try
        {
            var plan = await _plans.GetCurrentAsync();

            if (plan is null)
            {
                ShowNoPlanYet();
                return;
            }

            ShowPlan(plan);
        }
        catch (Exception)
        {
            ShowError();
        }
        finally
        {
            _busy = false;
        }
    }

    private void ShowLoading() =>
        Show(new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center });

    private void ShowError() =>
        Show(
            new Label
            {
                Text = "Няма връзка със сървъра.",
                FontSize = 16,
                HorizontalTextAlignment = TextAlignment.Center,
            },
            RetryButton("plan:retry"));

    private void ShowNoPlanYet() =>
        Show(
            new Label
            {
                Text = "Още нямаш план.",
                FontSize = 20,
                HorizontalTextAlignment = TextAlignment.Center,
            },
            new Label
            {
                Text = "Попълни въпросника и ще получиш няколко малки стъпки за тази седмица.",
                FontSize = 15,
                HorizontalTextAlignment = TextAlignment.Center,
            },
            new Button
            {
                Text = "Към въпросника",
                AutomationId = "plan:start-assessment",
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(async () => await AppNavigator.GoAsync(AppRoutes.RiskAssessment)),
            });

    private void ShowPlan(ActionPlanModel plan)
    {
        _plan = plan;

        var today = DateOnly.FromDateTime(DateTime.Now);

        var content = new List<IView>
        {
            new Label
            {
                Text = plan.Title,
                AutomationId = "plan:title",
                FontSize = 22,
                FontAttributes = FontAttributes.Bold,
            },
        };

        var todays = plan.Tasks.Where(task => task.IsForToday(today)).ToList();
        var later = plan.Tasks.Where(task => !task.IsForToday(today)).ToList();

        if (todays.Count > 0)
        {
            content.Add(SectionHeading("Днес"));
            content.AddRange(todays.Select(TaskCard));
        }

        if (later.Count > 0)
        {
            content.Add(SectionHeading("По-нататък тази седмица"));
            content.AddRange(later.Select(TaskCard));
        }

        Show([.. content]);
    }

    private static Label SectionHeading(string text) =>
        new()
        {
            Text = text,
            FontSize = 13,
            FontAttributes = FontAttributes.Bold,
            Opacity = 0.7,
            Margin = new Thickness(0, 8, 0, 0),
        };

    private View TaskCard(ActionPlanTask task)
    {
        var lines = new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                new Label
                {
                    Text = task.Title,
                    AutomationId = $"task:{task.TaskId}",
                    FontSize = 17,
                    FontAttributes = FontAttributes.Bold,

                    TextDecorations = task.IsCompleted
                        ? TextDecorations.Strikethrough
                        : TextDecorations.None,
                },
            },
        };

        if (!string.IsNullOrWhiteSpace(task.Description))
        {
            lines.Add(new Label { Text = task.Description, FontSize = 14, Opacity = 0.85 });
        }

        var card = new Border
        {
            Padding = new Thickness(16),
            Opacity = task.IsCompleted ? 0.6 : 1,
            StrokeThickness = 1,
            Stroke = Color.FromArgb("#40808080"),
            Content = lines,
        };

        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await ToggleAsync(task);
        card.GestureRecognizers.Add(tap);

        return card;
    }

    private async Task ToggleAsync(ActionPlanTask task)
    {
        if (_plan is null || !_togglingTaskIds.Add(task.TaskId))
        {
            return;
        }

        try
        {
            var updated = task.IsCompleted
                ? await _plans.UncompleteAsync(task.TaskId)
                : await _plans.CompleteAsync(task.TaskId);

            ShowPlan(new ActionPlanModel(
                _plan.PlanId,
                _plan.Title,
                _plan.Status,
                _plan.RiskAssessmentId,
                _plan.CreatedAt,
                [.. _plan.Tasks.Select(existing => existing.TaskId == updated.TaskId ? updated : existing)]));
        }
        catch (Exception)
        {
            await DisplayAlertAsync("Първата крачка", "Няма връзка със сървъра.", "Добре");
        }
        finally
        {
            _togglingTaskIds.Remove(task.TaskId);
        }
    }

    private Button RetryButton(string automationId) =>
        new()
        {
            Text = "Опитай отново",
            AutomationId = automationId,
            HorizontalOptions = LayoutOptions.Center,
            Command = new Command(async () => await LoadAsync()),
        };

    private void Show(params IView[] children)
    {
        _body.Clear();

        foreach (var child in children)
        {
            _body.Add(child);
        }
    }
}
