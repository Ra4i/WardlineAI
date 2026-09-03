using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Pages;

// The multi-step risk questionnaire: one question at a time, a progress bar, and
// Back to change an answer already given.
//
// The page knows nothing about the questions — not their wording, not their
// number, not what they measure. All of it comes from the API, so the bank is
// editable in the database without touching this file. QuestionnaireFlow holds
// the step state; this draws it.
//
// Built in code rather than XAML like the dashboards, and for the same reason:
// the layout is redrawn per step anyway, so a binding-and-triggers version would
// be more machinery than the screen contains.
public sealed class RiskAssessmentPage : ContentPage
{
    private const string Title_ = "Оценка на риска";

    private readonly RiskAssessmentService _assessments;
    private readonly ActionPlanService _plans;
    private readonly VerticalStackLayout _body = new() { Spacing = 16 };

    private QuestionnaireFlow? _flow;
    private bool _loaded;
    private bool _busy;

    // Set once the answers are stored. Retrying the score needs the id, and
    // having it is also what stops a retry from re-submitting the questionnaire.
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
                // Clears the floating SOS button, which sits over every page.
                Padding = new Thickness(24, 24, 24, 112),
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

            // An empty bank is an error, not an empty questionnaire: submitting
            // nothing would store an assessment that measured nothing.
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
            // Retry-able, never a blank screen — the same rule the dashboards
            // follow for a failed load.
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

        Show(
            new Label
            {
                Text = "Изпращане…",
                FontSize = 18,
                HorizontalTextAlignment = TextAlignment.Center,
            },
            new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center });

        try
        {
            var submitted = await _assessments.SubmitAsync(submission);

            _assessmentId = submitted.AssessmentId;
            ShowDone(submitted);
        }
        catch (Exception)
        {
            // The answers are still in _flow, so retrying costs the user
            // nothing — which is the whole reason a failed submit does not
            // clear the page.
            ShowSubmitFailed();
        }
        finally
        {
            _busy = false;
        }
    }

    // Retries scoring an assessment whose answers are already stored. Failing
    // here changes nothing the user owns: they stay on the same screen, still
    // able to try again.
    private async Task RetryScoreAsync()
    {
        if (_busy || _assessmentId is not { } assessmentId)
        {
            return;
        }

        _busy = true;

        Show(
            new Label
            {
                Text = "Изчисляване…",
                FontSize = 18,
                HorizontalTextAlignment = TextAlignment.Center,
            },
            new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center });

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

    // ---- The states ---------------------------------------------------------

    private void ShowLoading() =>
        Show(new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center });

    private void ShowError(string message) =>
        Show(
            new Label { Text = message, FontSize = 16, HorizontalTextAlignment = TextAlignment.Center },
            new Button
            {
                Text = "Опитай отново",
                AutomationId = "assessment:retry",
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(async () => await LoadAsync()),
            });

    private void ShowSubmitFailed() =>
        Show(
            new Label
            {
                Text = "Отговорите не бяха изпратени. Опитай отново.",
                FontSize = 16,
                HorizontalTextAlignment = TextAlignment.Center,
            },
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
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(ShowQuestion),
            });

    private void ShowDone(SubmittedAssessmentResponse submitted)
    {
        // A level the client does not recognise is treated as no result at all
        // rather than printed raw: the user would have no way to read it, and
        // guessing at what it means is not the client's call to make.
        if (!submitted.Scored || RiskLevels.LabelFor(submitted.Level) is not { } label)
        {
            ShowPendingScore();
            return;
        }

        Show(
            new Label
            {
                Text = "Благодарим ти.",
                FontSize = 22,
                HorizontalTextAlignment = TextAlignment.Center,
            },
            new Label
            {
                Text = label,
                AutomationId = "assessment:level",
                FontSize = 19,
                FontAttributes = FontAttributes.Bold,
                HorizontalTextAlignment = TextAlignment.Center,
            },
            new Label
            {
                Text = "Това не е диагноза. То е отправна точка за следващата стъпка.",
                FontSize = 14,
                Opacity = 0.8,
                HorizontalTextAlignment = TextAlignment.Center,
            },
            new Button
            {
                // The point of the whole flow: nobody leaves the questionnaire
                // holding a bare score. The plan is generated here and the user
                // is taken straight to it.
                Text = "Виж какво можеш да направиш",
                AutomationId = "assessment:see-plan",
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(async () => await ShowPlanAsync()),
            });
    }

    // Generates the plan for the assessment just submitted, then opens it.
    //
    // A failure here costs the user nothing they have earned: the answers and
    // the score are already stored, and the plan screen generates on its own
    // terms too, so the fallback is simply to go there.
    private async Task ShowPlanAsync()
    {
        if (_busy || _assessmentId is not { } assessmentId)
        {
            return;
        }

        _busy = true;

        Show(
            new Label
            {
                Text = "Подготвяме плана ти…",
                FontSize = 18,
                HorizontalTextAlignment = TextAlignment.Center,
            },
            new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center });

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
            new Label
            {
                Text = "Планът ти не можа да се подготви.",
                FontSize = 18,
                HorizontalTextAlignment = TextAlignment.Center,
            },
            new Label
            {
                Text = "Отговорите ти са запазени. Опитай пак след малко.",
                FontSize = 15,
                HorizontalTextAlignment = TextAlignment.Center,
            },
            new Button
            {
                Text = "Опитай отново",
                AutomationId = "assessment:retry-plan",
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(async () => await ShowPlanAsync()),
            },
            new Button
            {
                Text = "Готово",
                AutomationId = "assessment:done",
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(async () => await AppNavigator.GoBackAsync()),
            });

    // The answers are stored; only the score is missing. Saying exactly that,
    // with a way to try again — rather than showing a number nobody calculated,
    // or implying the questionnaire has to be taken again.
    private void ShowPendingScore() =>
        Show(
            new Label
            {
                Text = "Благодарим ти.",
                FontSize = 22,
                HorizontalTextAlignment = TextAlignment.Center,
            },
            new Label
            {
                Text = "Отговорите ти са запазени, но резултатът още не е изчислен.",
                FontSize = 15,
                HorizontalTextAlignment = TextAlignment.Center,
            },
            new Button
            {
                Text = "Опитай отново",
                AutomationId = "assessment:retry-score",
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(async () => await RetryScoreAsync()),
            },
            new Button
            {
                Text = "Готово",
                AutomationId = "assessment:done",
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(async () => await AppNavigator.GoBackAsync()),
            });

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
                FontSize = 13,
                Opacity = 0.7,
            },
            new ProgressBar { Progress = _flow.Progress },
            new Label
            {
                Text = question.Prompt,
                FontSize = 20,
                FontAttributes = FontAttributes.Bold,
            },
        };

        var selected = _flow.SelectedValue;

        foreach (var option in question.Options)
        {
            var isSelected = selected == option.Value;
            var value = option.Value;

            content.Add(new Button
            {
                Text = option.Label,
                AutomationId = $"option:{question.Id}:{value}",

                // The selected answer is filled, the rest outlined. Going back
                // to a question shows what was picked rather than a blank slate.
                BorderWidth = isSelected ? 0 : 1,
                BorderColor = Color.FromArgb("#40808080"),
                Opacity = isSelected ? 1 : 0.85,
                HorizontalOptions = LayoutOptions.Fill,
                Command = new Command(() =>
                {
                    _flow.Select(value);

                    // Redrawn rather than advanced automatically: on a
                    // questionnaire about drug use and depression, a tap that
                    // both answers and moves on makes a mis-tap expensive.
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

            // Unanswered means no way forward: the API rejects a submission
            // with a gap, so allowing a skip would only produce a 400 later.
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
    // Grid.SetColumn as something that chains, so the two-button row reads as
    // one expression rather than three statements and a local.
    public static Grid Place(this Grid grid, View child, int column)
    {
        Grid.SetColumn(child, column);

        return grid;
    }
}
