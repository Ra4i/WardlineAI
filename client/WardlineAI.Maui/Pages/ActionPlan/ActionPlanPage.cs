
namespace WardlineAI.Maui.Pages.ActionPlan;

using WardlineAI.Maui.Controls;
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
                Padding = new Thickness(16, 16, 16, ScreenInsets.SosBottom),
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
            Centered(new Label { Text = "Няма връзка със сървъра." }),
            RetryButton("plan:retry"));

    private void ShowNoPlanYet() =>
        Show(
            Centered(new Label { Text = "Още нямаш план.", Style = AppResources.StyleOf("TitleLabel") }),
            Centered(new Label
            {
                Text = "Попълни въпросника и ще получиш няколко малки стъпки за тази седмица.",
                TextColor = AppResources.ColorOf("TextMuted"),
            }),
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
                Style = AppResources.StyleOf("TitleLabel"),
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
            Style = AppResources.StyleOf("CaptionLabel"),
            FontAttributes = FontAttributes.Bold,
            Margin = new Thickness(0, 8, 0, 0),
        };

    // A done task differs by more than colour: a check in a filled circle, and struck-through text.
    private View TaskCard(ActionPlanTask task)
    {
        var done = task.IsCompleted;

        var control = new Border
        {
            WidthRequest = 48,
            HeightRequest = 48,
            Padding = 0,
            StrokeThickness = 2,
            Stroke = new SolidColorBrush(AppResources.ColorOf("Primary")),
            BackgroundColor = AppResources.ColorOf(done ? "Primary" : "Surface"),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 24 },
            VerticalOptions = LayoutOptions.Center,
        };

        if (done)
        {
            control.Content = new Image
            {
                Source = "check",
                WidthRequest = 24,
                HeightRequest = 24,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
            };
        }

        var lines = new VerticalStackLayout
        {
            Spacing = 4,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label
                {
                    Text = task.Title,
                    AutomationId = $"task:{task.TaskId}",
                    Style = AppResources.StyleOf("HeadingLabel"),
                    TextColor = AppResources.ColorOf(done ? "TextMuted" : "Text"),
                    TextDecorations = done ? TextDecorations.Strikethrough : TextDecorations.None,
                },
            },
        };

        if (!string.IsNullOrWhiteSpace(task.Description))
        {
            lines.Add(new Label { Text = task.Description, TextColor = AppResources.ColorOf("TextMuted") });
        }

        var row = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
            },
            ColumnSpacing = 16,
        };

        row.Add(control, 0);
        row.Add(lines, 1);

        var card = new Border
        {
            Style = AppResources.StyleOf("Card"),
            BackgroundColor = AppResources.ColorOf(done ? "PrimarySoft" : "Surface"),
            MinimumHeightRequest = 72,
            Content = row,
        };

        SemanticProperties.SetDescription(card, $"{task.Title}. {(done ? "Изпълнена" : "Не е изпълнена")}");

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

    private static Label Centered(Label label)
    {
        label.HorizontalTextAlignment = TextAlignment.Center;

        return label;
    }

    private void Show(params IView[] children)
    {
        _body.Clear();

        foreach (var child in children)
        {
            _body.Add(child);
        }
    }
}
