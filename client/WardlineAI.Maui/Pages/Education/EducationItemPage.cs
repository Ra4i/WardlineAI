using System.Text.Json;
using WardlineAI.Maui.Controls;

namespace WardlineAI.Maui.Pages.Education;

public sealed class EducationItemPage : ContentPage
{
    private readonly VerticalStackLayout _body = new() { Spacing = 16 };

    public EducationItemPage(EducationSelection selection)
    {
        Shell.SetNavBarIsVisible(this, true);

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(16, 16, 16, ScreenInsets.SosBottom),
                Children = { _body },
            },
        };

        if (selection.Current is not { } item)
        {
            Title = EducationLabels.Unavailable;
            Show(Unavailable());

            return;
        }

        Title = item.Title;
        Show(BuildViewer(item));
    }

    private View BuildViewer(EducationItem item)
    {
        try
        {
            return item.ContentType switch
            {
                EducationContentTypes.Video => VideoViewer(item),
                EducationContentTypes.Story => StoryViewer(item),
                EducationContentTypes.Simulation => SimulationViewer(item),
                EducationContentTypes.Quiz => QuizViewer(item),
                EducationContentTypes.Testimonial => TestimonialViewer(item),
                _ => Unavailable(),
            };
        }
        catch (Exception)
        {
            return Unavailable();
        }
    }

    private View VideoViewer(EducationItem item)
    {
        var body = item.Body;
        var url = body.TryGetProperty("url", out var urlProp) ? urlProp.GetString() : null;

        if (string.IsNullOrWhiteSpace(url))
        {
            return Unavailable();
        }

        var duration = body.TryGetProperty("durationSeconds", out var durationProp)
            && durationProp.TryGetInt32(out var seconds)
                ? seconds
                : (int?)null;

        var stack = new VerticalStackLayout { Spacing = 12 };
        stack.Add(ItemTitle(item));

        if (duration is { } totalSeconds)
        {
            stack.Add(Caption(EducationLabels.Duration(totalSeconds)));
        }

        stack.Add(new Button
        {
            Text = EducationLabels.OpenVideo,
            AutomationId = "education-item:open-video",
            Command = new Command(async () =>
            {
                try
                {
                    await Launcher.Default.OpenAsync(url);
                }
                catch (Exception)
                {
                }
            }),
        });

        return stack;
    }

    private View StoryViewer(EducationItem item)
    {
        if (!item.Body.TryGetProperty("paragraphs", out var paragraphs)
            || paragraphs.ValueKind != JsonValueKind.Array)
        {
            return Unavailable();
        }

        var stack = new VerticalStackLayout { Spacing = 12 };
        stack.Add(ItemTitle(item));

        foreach (var paragraph in paragraphs.EnumerateArray())
        {
            var text = paragraph.GetString();

            if (!string.IsNullOrWhiteSpace(text))
            {
                stack.Add(new Label { Text = text, LineHeight = 1.3 });
            }
        }

        return stack;
    }

    private View SimulationViewer(EducationItem item)
    {
        if (!item.Body.TryGetProperty("steps", out var stepsProp) || stepsProp.ValueKind != JsonValueKind.Array)
        {
            return Unavailable();
        }

        var steps = stepsProp.EnumerateArray().ToList();

        if (steps.Count == 0)
        {
            return Unavailable();
        }

        var container = new VerticalStackLayout { Spacing = 12 };
        var stepIndex = 0;

        void Render()
        {
            container.Clear();
            container.Add(ItemTitle(item));
            container.Add(Caption(EducationLabels.StepNumber(stepIndex + 1, steps.Count)));

            var step = steps[stepIndex];
            var prompt = step.TryGetProperty("prompt", out var promptProp) ? promptProp.GetString() : null;

            container.Add(new Label { Text = prompt ?? string.Empty, Style = AppResources.StyleOf("HeadingLabel") });

            if (step.TryGetProperty("choices", out var choicesProp) && choicesProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var choice in choicesProp.EnumerateArray())
                {
                    var text = choice.GetString();

                    if (string.IsNullOrWhiteSpace(text))
                    {
                        continue;
                    }

                    container.Add(new Button
                    {
                        Text = text,
                        Style = AppResources.StyleOf("SecondaryButton"),
                        Command = new Command(() =>
                        {
                            if (stepIndex < steps.Count - 1)
                            {
                                stepIndex++;
                                Render();
                            }
                        }),
                    });
                }
            }

            if (stepIndex > 0)
            {
                container.Add(new Button
                {
                    Text = EducationLabels.Back,
                    Style = AppResources.StyleOf("TextButton"),
                    Command = new Command(() =>
                    {
                        stepIndex--;
                        Render();
                    }),
                });
            }
        }

        Render();

        return container;
    }

    private View QuizViewer(EducationItem item)
    {
        var questions = EducationQuizQuestion.ParseAll(item.Body);

        if (questions.Count == 0)
        {
            return Unavailable();
        }

        var flow = new EducationQuizFlow(questions);
        var container = new VerticalStackLayout { Spacing = 12 };

        void Render()
        {
            container.Clear();
            container.Add(ItemTitle(item));
            container.Add(Caption(EducationLabels.StepNumber(flow.CurrentNumber, flow.Count)));

            var question = flow.Current;
            container.Add(new Label { Text = question.Prompt, Style = AppResources.StyleOf("HeadingLabel") });

            for (var i = 0; i < question.Options.Count; i++)
            {
                var optionIndex = i;
                var isSelected = flow.SelectedOptionIndex == optionIndex;

                container.Add(new Button
                {
                    Text = question.Options[optionIndex],
                    Style = AppResources.StyleOf(isSelected ? "PrimaryButton" : "SecondaryButton"),
                    Command = new Command(() =>
                    {
                        flow.Select(optionIndex);
                        Render();
                    }),
                });
            }

            var back = new Button
            {
                Text = EducationLabels.Back,
                Style = AppResources.StyleOf("SecondaryButton"),
                IsEnabled = flow.CanGoBack,
                Opacity = flow.CanGoBack ? 1 : 0.5,
                Command = new Command(() =>
                {
                    flow.Back();
                    Render();
                }),
            };

            var forward = new Button
            {
                Text = flow.IsOnLastQuestion ? EducationLabels.SeeResult : EducationLabels.Forward,
                IsEnabled = flow.IsOnLastQuestion ? flow.IsComplete : flow.CanGoForward,
                Opacity = (flow.IsOnLastQuestion ? flow.IsComplete : flow.CanGoForward) ? 1 : 0.5,
                Command = new Command(() =>
                {
                    if (flow.IsOnLastQuestion)
                    {
                        ShowQuizResult(container, item, flow);
                        return;
                    }

                    flow.Forward();
                    Render();
                }),
            };

            var nav = new Grid
            {
                ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) },
                ColumnSpacing = 12,
                Children = { back, forward },
            };
            Grid.SetColumn(back, 0);
            Grid.SetColumn(forward, 1);

            container.Add(nav);
        }

        Render();

        return container;
    }

    private static void ShowQuizResult(VerticalStackLayout container, EducationItem item, EducationQuizFlow flow)
    {
        container.Clear();
        container.Add(ItemTitle(item));
        container.Add(new Border
        {
            Style = AppResources.StyleOf("Card"),
            Padding = new Thickness(16, 24),
            Content = new Label
            {
                Text = EducationLabels.QuizScore(flow.CorrectCount(), flow.Count),
                AutomationId = "education-item:quiz-score",
                Style = AppResources.StyleOf("HeadingLabel"),
                HorizontalTextAlignment = TextAlignment.Center,
            },
        });
    }

    private View TestimonialViewer(EducationItem item)
    {
        var body = item.Body;
        var quote = body.TryGetProperty("quote", out var quoteProp) ? quoteProp.GetString() : null;

        if (string.IsNullOrWhiteSpace(quote))
        {
            return Unavailable();
        }

        var author = body.TryGetProperty("author", out var authorProp) ? authorProp.GetString() : null;

        var stack = new VerticalStackLayout { Spacing = 12 };
        stack.Add(new Label { Text = $"“{quote}”", FontSize = 20, FontAttributes = FontAttributes.Italic });

        if (!string.IsNullOrWhiteSpace(author))
        {
            stack.Add(Caption($"— {author}"));
        }

        return new Border { Style = AppResources.StyleOf("Card"), Content = stack };
    }

    // A missing or malformed item gets the same calm card as any other empty state.
    private static Border Unavailable() =>
        new()
        {
            Style = AppResources.StyleOf("Card"),
            Padding = new Thickness(16, 24),
            Content = new Label
            {
                Text = EducationLabels.Unavailable,
                HorizontalTextAlignment = TextAlignment.Center,
                TextColor = AppResources.ColorOf("TextMuted"),
            },
        };

    private static Label ItemTitle(EducationItem item) =>
        new() { Text = item.Title, Style = AppResources.StyleOf("TitleLabel") };

    private static Label Caption(string text) =>
        new() { Text = text, Style = AppResources.StyleOf("CaptionLabel") };

    private void Show(View content)
    {
        _body.Clear();
        _body.Add(content);
    }
}
