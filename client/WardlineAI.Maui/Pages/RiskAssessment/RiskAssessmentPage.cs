using WardlineAI.Maui.Controls;

namespace WardlineAI.Maui.Pages.RiskAssessment;

public sealed class RiskAssessmentPage : ContentPage
{
    private const string Title_ = "Оценка на риска";

    private const string HelperLine = "Няма правилни или грешни отговори. Избери това, което е най-близо до теб.";
    private const string HighSupport = "Ако ти е много тежко, има хора, които могат да помогнат.";
    private const string HighLink = "Виж къде да потърсиш помощ";

    private readonly RiskAssessmentService _assessments;
    private readonly ActionPlanService _plans;
    private readonly VerticalStackLayout _body = new() { Spacing = 16 };

    private QuestionnaireFlow? _flow;
    private bool _loaded;
    private bool _busy;

    private string? _assessmentId;

    public RiskAssessmentPage(RiskAssessmentService assessments, ActionPlanService plans)
    {
        _assessments = assessments;
        _plans = plans;

        Title = Title_;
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

        if (!_loaded)
        {
            await LoadAsync();
        }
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
            var questions = await _assessments.GetQuestionsAsync();

            if (questions.Count == 0)
            {
                ShowError("Въпросникът не е наличен в момента.");
                return;
            }

            _flow = new QuestionnaireFlow(questions);
            _loaded = true;
            ShowQuestion();
        }
        catch (Exception)
        {
            ShowError("Няма връзка със сървъра.");
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task SubmitAsync()
    {
        if (_busy || _flow is null || !_flow.IsComplete)
        {
            return;
        }

        _busy = true;
        var submission = _flow.BuildSubmission();

        ShowWorking("Изпращане…");

        try
        {
            var submitted = await _assessments.SubmitAsync(submission);

            _assessmentId = submitted.AssessmentId;
            ShowDone(submitted);
        }
        catch (Exception)
        {
            ShowSubmitFailed();
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task RetryScoreAsync()
    {
        if (_busy || _assessmentId is not { } assessmentId)
        {
            return;
        }

        _busy = true;

        ShowWorking("Изчисляване…");

        try
        {
            ShowDone(await _assessments.ScoreAsync(assessmentId));
        }
        catch (Exception)
        {
            ShowPendingScore();
        }
        finally
        {
            _busy = false;
        }
    }

    private void ShowLoading() =>
        Show(new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center });

    private void ShowWorking(string text) =>
        Show(Heading(text), new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center });

    private void ShowError(string message) =>
        Show(
            Body(message),
            new Button
            {
                Text = "Опитай отново",
                AutomationId = "assessment:retry",
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(async () => await LoadAsync()),
            });

    private void ShowSubmitFailed() =>
        Show(
            Body("Отговорите не бяха изпратени. Опитай отново."),
            new Button
            {
                Text = "Изпрати отново",
                AutomationId = "assessment:resubmit",
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(async () => await SubmitAsync()),
            },
            new Button
            {
                Text = "Назад към въпросите",
                AutomationId = "assessment:back-to-questions",
                Style = AppResources.StyleOf("SecondaryButton"),
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(ShowQuestion),
            });

    private void ShowDone(SubmittedAssessmentResponse submitted)
    {
        if (!submitted.Scored || RiskLevels.LabelFor(submitted.Level) is not { } label)
        {
            ShowPendingScore();
            return;
        }

        var content = new List<IView>
        {
            BigHeading("Благодарим ти."),
            LevelCard(label, submitted.Level),
            Body("Това не е диагноза. То е отправна точка за следващата стъпка.", muted: true),
        };

        if (submitted.Level == RiskLevels.High)
        {
            content.Add(new Border
            {
                Style = AppResources.StyleOf("Card"),
                BackgroundColor = AppResources.ColorOf("PrimarySoft"),
                Content = new VerticalStackLayout
                {
                    Spacing = 12,
                    Children =
                    {
                        Body(HighSupport),
                        new Button
                        {
                            Text = HighLink,
                            AutomationId = "assessment:crisis-resources",
                            Style = AppResources.StyleOf("SecondaryButton"),
                            Command = new Command(async () => await AppNavigator.GoAsync(AppRoutes.Sos)),
                        },
                    },
                },
            });
        }

        content.Add(new Button
        {
            Text = "Виж какво можеш да направиш",
            AutomationId = "assessment:see-plan",
            Command = new Command(async () => await ShowPlanAsync()),
        });

        Show([.. content]);
    }

    // The level as a calm three-step scale in the palette. No red: that is for SOS only.
    private static Border LevelCard(string label, string? level)
    {
        var filled = level switch
        {
            RiskLevels.Low => 1,
            RiskLevels.Moderate => 2,
            _ => 3,
        };

        var scale = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
            },
            ColumnSpacing = 6,
        };

        for (var step = 0; step < 3; step++)
        {
            scale.Add(
                new Border
                {
                    HeightRequest = 12,
                    StrokeThickness = 1.5,
                    Stroke = new SolidColorBrush(AppResources.ColorOf(step < filled ? "Primary" : "InputBorder")),
                    BackgroundColor = AppResources.ColorOf(step < filled ? "Primary" : "Surface"),
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 6 },
                },
                step);
        }

        return new Border
        {
            Style = AppResources.StyleOf("Card"),
            Padding = new Thickness(20),
            Content = new VerticalStackLayout
            {
                Spacing = 16,
                Children =
                {
                    new Label
                    {
                        Text = label,
                        AutomationId = "assessment:level",
                        Style = AppResources.StyleOf("TitleLabel"),
                        HorizontalTextAlignment = TextAlignment.Center,
                    },
                    scale,
                },
            },
        };
    }

    private async Task ShowPlanAsync()
    {
        if (_busy || _assessmentId is not { } assessmentId)
        {
            return;
        }

        _busy = true;

        ShowWorking("Подготвяме плана ти…");

        try
        {
            await _plans.GenerateAsync(assessmentId);
            await AppNavigator.GoAsync(AppRoutes.ActionPlan);
        }
        catch (Exception)
        {
            ShowPlanFailed();
        }
        finally
        {
            _busy = false;
        }
    }

    private void ShowPlanFailed() =>
        Show(
            Heading("Планът ти не можа да се подготви."),
            Body("Отговорите ти са запазени. Опитай пак след малко.", muted: true),
            new Button
            {
                Text = "Опитай отново",
                AutomationId = "assessment:retry-plan",
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(async () => await ShowPlanAsync()),
            },
            DoneButton());

    private void ShowPendingScore() =>
        Show(
            BigHeading("Благодарим ти."),
            Body("Отговорите ти са запазени, но резултатът още не е изчислен.", muted: true),
            new Button
            {
                Text = "Опитай отново",
                AutomationId = "assessment:retry-score",
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(async () => await RetryScoreAsync()),
            },
            DoneButton());

    private static Button DoneButton() =>
        new()
        {
            Text = "Готово",
            AutomationId = "assessment:done",
            Style = AppResources.StyleOf("TextButton"),
            HorizontalOptions = LayoutOptions.Center,
            Command = new Command(async () => await AppNavigator.GoBackAsync()),
        };

    private void ShowQuestion()
    {
        if (_flow is null)
        {
            return;
        }

        var question = _flow.Current;

        var content = new List<IView>
        {
            new Label
            {
                Text = $"Въпрос {_flow.CurrentNumber} от {_flow.Count}",
                Style = AppResources.StyleOf("CaptionLabel"),
            },
            new ProgressBar { Progress = _flow.Progress },
            new Label { Text = question.Prompt, Style = AppResources.StyleOf("TitleLabel") },
            Body(HelperLine, muted: true, centered: false),
        };

        var selected = _flow.SelectedValue;

        foreach (var option in question.Options)
        {
            var isSelected = selected == option.Value;
            var value = option.Value;

            // Selected: filled and bold. Unselected: outlined on the surface.
            content.Add(new Button
            {
                Text = option.Label,
                AutomationId = $"option:{question.Id}:{value}",

                BackgroundColor = AppResources.ColorOf(isSelected ? "Primary" : "Surface"),
                TextColor = AppResources.ColorOf(isSelected ? "White" : "Text"),
                BorderColor = AppResources.ColorOf(isSelected ? "PrimaryDark" : "InputBorder"),
                BorderWidth = isSelected ? 2 : 1.5,
                FontAttributes = isSelected ? FontAttributes.Bold : FontAttributes.None,
                CornerRadius = 12,
                MinimumHeightRequest = 56,
                Padding = new Thickness(16, 12),
                HorizontalOptions = LayoutOptions.Fill,
                Command = new Command(() =>
                {
                    _flow.Select(value);

                    ShowQuestion();
                }),
            });
        }

        content.Add(BuildNavigation());

        Show([.. content]);
    }

    private View BuildNavigation()
    {
        var flow = _flow!;

        var back = new Button
        {
            Text = "Назад",
            AutomationId = "assessment:back",
            Style = AppResources.StyleOf("SecondaryButton"),
            IsEnabled = flow.CanGoBack,
            Command = new Command(() =>
            {
                flow.Back();
                ShowQuestion();
            }),
        };

        var forward = new Button
        {
            Text = flow.IsOnLastQuestion ? "Изпрати" : "Напред",
            AutomationId = flow.IsOnLastQuestion ? "assessment:submit" : "assessment:forward",

            IsEnabled = flow.IsOnLastQuestion ? flow.IsComplete : flow.CanGoForward,
            Command = new Command(async () =>
            {
                if (flow.IsOnLastQuestion)
                {
                    await SubmitAsync();
                    return;
                }

                flow.Forward();
                ShowQuestion();
            }),
        };

        Dim(back);
        Dim(forward);

        return new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
            },
            ColumnSpacing = 12,
            Children = { back, forward },
        }
        .Place(back, 0)
        .Place(forward, 1);
    }

    // Android keeps an explicit background on a disabled button, so show it ourselves.
    private static void Dim(Button button)
    {
        if (button.IsEnabled)
        {
            return;
        }

        button.BackgroundColor = AppResources.ColorOf("PrimarySoft");
        button.BorderColor = AppResources.ColorOf("Border");
        button.TextColor = AppResources.ColorOf("TextMuted");
    }

    private static Label BigHeading(string text) =>
        new() { Text = text, Style = AppResources.StyleOf("TitleLabel"), HorizontalTextAlignment = TextAlignment.Center };

    private static Label Heading(string text) =>
        new() { Text = text, Style = AppResources.StyleOf("HeadingLabel"), HorizontalTextAlignment = TextAlignment.Center };

    private static Label Body(string text, bool muted = false, bool centered = true)
    {
        var label = new Label
        {
            Text = text,
            HorizontalTextAlignment = centered ? TextAlignment.Center : TextAlignment.Start,
        };

        if (muted)
        {
            label.TextColor = AppResources.ColorOf("TextMuted");
        }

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

file static class GridExtensions
{
    public static Grid Place(this Grid grid, View child, int column)
    {
        Grid.SetColumn(child, column);

        return grid;
    }
}
