using System.Text.Json;

namespace WardlineAI.Maui.Pages.Education;

// One item from the content library, rendered by its ContentType — TASK-029.
// The item itself comes from EducationSelection, set by EducationPage just
// before navigating here: AppNavigator's routes carry no parameters of their
// own, so this is the one payload this screen needs that the route string
// cannot carry — see EducationSelection.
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
                Padding = new Thickness(24, 24, 24, 112),
                Children = { _body },
            },
        };

        if (selection.Current is not { } item)
        {
            // Reached with nothing selected — a stale back-navigation, or a
            // future deep link this screen does not support yet. Said
            // plainly rather than shown as a blank or broken page.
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
            // A body that does not match its own ContentType's documented
            // shape must not crash the screen — the library is curated data,
            // not user input, but "curated" is not the same as "guaranteed".
            return Unavailable();
        }
    }

    // ---- Per-type viewers -----------------------------------------------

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
        stack.Add(new Label { Text = item.Title, FontSize = 22, FontAttributes = FontAttributes.Bold });

        if (duration is { } totalSeconds)
        {
            stack.Add(new Label { Text = EducationLabels.Duration(totalSeconds), FontSize = 14, Opacity = 0.7 });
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
                    // No app on the device handles the link, or the link
                    // itself is broken. Either way, staying on this screen
                    // costs the reader nothing.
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
        stack.Add(new Label { Text = item.Title, FontSize = 22, FontAttributes = FontAttributes.Bold });

        foreach (var paragraph in paragraphs.EnumerateArray())
        {
            var text = paragraph.GetString();

            if (!string.IsNullOrWhiteSpace(text))
            {
                stack.Add(new Label { Text = text, FontSize = 16, LineHeight = 1.3 });
            }
        }

        return stack;
    }

    // A short branching walk: each step shows a prompt and, if it has any,
    // a button per choice. Tapping a choice just advances — the body carries
    // no outcome per choice yet, so every path is the same length today; the
    // shape leaves room for that without a client change once it does.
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
            container.Add(new Label { Text = item.Title, FontSize = 22, FontAttributes = FontAttributes.Bold });
            container.Add(new Label
            {
                Text = EducationLabels.StepNumber(stepIndex + 1, steps.Count),
                FontSize = 13,
                Opacity = 0.7,
            });

            var step = steps[stepIndex];
            var prompt = step.TryGetProperty("prompt", out var promptProp) ? promptProp.GetString() : null;

            container.Add(new Label { Text = prompt ?? string.Empty, FontSize = 18 });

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
            container.Add(new Label { Text = item.Title, FontSize = 22, FontAttributes = FontAttributes.Bold });
            container.Add(new Label
            {
                Text = EducationLabels.StepNumber(flow.CurrentNumber, flow.Count),
                FontSize = 13,
                Opacity = 0.7,
            });

            var question = flow.Current;
            container.Add(new Label { Text = question.Prompt, FontSize = 18, FontAttributes = FontAttributes.Bold });

            for (var i = 0; i < question.Options.Count; i++)
            {
                var optionIndex = i;
                var isSelected = flow.SelectedOptionIndex == optionIndex;

                container.Add(new Button
                {
                    Text = question.Options[optionIndex],
                    BorderWidth = isSelected ? 0 : 1,
                    BorderColor = Color.FromArgb("#40808080"),
                    Opacity = isSelected ? 1 : 0.85,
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
                IsEnabled = flow.CanGoBack,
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
        container.Add(new Label { Text = item.Title, FontSize = 22, FontAttributes = FontAttributes.Bold });
        container.Add(new Label
        {
            Text = EducationLabels.QuizScore(flow.CorrectCount(), flow.Count),
            AutomationId = "education-item:quiz-score",
            FontSize = 20,
            FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.Center,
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
            stack.Add(new Label { Text = $"— {author}", FontSize = 14, Opacity = 0.7 });
        }

        return stack;
    }

    private static Label Unavailable() =>
        new() { Text = EducationLabels.Unavailable, FontSize = 16, HorizontalTextAlignment = TextAlignment.Center };

    private void Show(View content)
    {
        _body.Clear();
        _body.Add(content);
    }
}
