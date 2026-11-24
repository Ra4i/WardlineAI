using WardlineAI.Maui.Controls;

namespace WardlineAI.Maui.Pages.Education;

// One page for every entry of the drug A–Z, opened as substance?slug=<slug>.
// Sections follow the order of the A–Z file and an empty one is not drawn.
public sealed class SubstancePage : ContentPage, IQueryAttributable
{
    private readonly SubstanceDirectory _substances;
    private readonly VerticalStackLayout _body = new() { Spacing = 16 };

    private string? _slug;
    private bool _busy;

    public SubstancePage(SubstanceDirectory substances)
    {
        _substances = substances;

        Title = SubstanceLabels.SectionTitle;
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

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _slug = query.TryGetValue("slug", out var slug) ? slug as string : null;

        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;

        if (_substances.Find(_slug) is null)
        {
            ShowLoading();
        }

        try
        {
            if (await _substances.FindAsync(_slug) is { } entry)
            {
                Show(entry);
            }
            else
            {
                Title = EducationLabels.Unavailable;
                Replace(StateCard(EducationLabels.Unavailable));
            }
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

    private void Show(SubstanceEntry entry)
    {
        Title = entry.Title;

        var children = new List<View>
        {
            new Label { Text = entry.Title, Style = AppResources.StyleOf("TitleLabel") },
            new Border
            {
                Style = AppResources.StyleOf("Chip"),
                Padding = new Thickness(10, 2),
                Content = new Label
                {
                    Text = SubstanceLabels.CategoryLabel(entry.Category),
                    Style = AppResources.StyleOf("CaptionLabel"),
                },
            },
        };

        // The way out comes before the reading.
        if (SubstanceCatalog.HasEmergencySigns(entry))
        {
            children.Add(EmergencyBlock());
        }

        children.AddRange(SubstanceCatalog.Sections(entry).Select(SectionView));
        children.Add(Footer(entry));

        Replace([.. children]);
    }

    private static View SectionView(SubstanceSection section)
    {
        var stack = new VerticalStackLayout
        {
            Spacing = 8,
            Children = { new Label { Text = section.Heading, Style = AppResources.StyleOf("HeadingLabel") } },
        };

        foreach (var line in section.Lines)
        {
            stack.Add(new Label { Text = section.IsList ? $"•  {line}" : line, LineHeight = 1.3 });
        }

        return new Border { Style = AppResources.StyleOf("Card"), Content = stack };
    }

    private static Border EmergencyBlock()
    {
        var sos = AppResources.ColorOf("Sos");

        return new Border
        {
            Style = AppResources.StyleOf("Card"),
            Stroke = sos,
            StrokeThickness = 2,
            Padding = new Thickness(20, 16),
            Content = new VerticalStackLayout
            {
                Spacing = 12,
                Children =
                {
                    new Label
                    {
                        Text = SubstanceLabels.EmergencyTitle,
                        AutomationId = "substance:emergency",
                        Style = AppResources.StyleOf("HeadingLabel"),
                        TextColor = sos,
                    },
                    new Button
                    {
                        Text = SubstanceLabels.EmergencyCall,
                        AutomationId = "substance:call-112",
                        BackgroundColor = sos,
                        MinimumHeightRequest = 56,
                        Command = new Command(async () => await Dialer.CallAsync(CrisisResourcesService.EmergencyNumber)),
                    },
                    new Button
                    {
                        Text = ScreenLabels.Sos,
                        AutomationId = "substance:sos",
                        Style = AppResources.StyleOf("SecondaryButton"),
                        Command = new Command(async () => await AppNavigator.GoAsync(AppRoutes.Sos)),
                    },
                },
            },
        };
    }

    private static View Footer(SubstanceEntry entry)
    {
        var footer = new VerticalStackLayout { Spacing = 12, Margin = new Thickness(0, 8, 0, 0) };

        if (Uri.TryCreate(entry.SourceUrl, UriKind.Absolute, out var source))
        {
            footer.Add(Link(SubstanceLabels.Source, "substance:source", async () =>
            {
                try
                {
                    await Browser.Default.OpenAsync(source, BrowserLaunchMode.External);
                }
                catch (Exception)
                {
                }
            }));
        }

        footer.Add(new Label { Text = SubstanceLabels.Disclaimer, Style = AppResources.StyleOf("CaptionLabel") });

        footer.Add(Link(SubstanceLabels.Helpline, "substance:helpline",
            async () => await Dialer.CallAsync(SubstanceLabels.HelplineNumber)));

        return footer;
    }

    // A line of text that does something when tapped, tall enough to hit.
    private static Label Link(string text, string automationId, Func<Task> action)
    {
        var label = new Label
        {
            Text = text,
            AutomationId = automationId,
            TextColor = AppResources.ColorOf("Primary"),
            TextDecorations = TextDecorations.Underline,
            MinimumHeightRequest = (double)Application.Current!.Resources["MinTouch"],
            VerticalTextAlignment = TextAlignment.Center,
        };

        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await action();
        label.GestureRecognizers.Add(tap);

        return label;
    }

    private void ShowLoading() =>
        Replace(new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center });

    // The same error state as the Education list.
    private void ShowError() =>
        Replace(
            StateCard(EducationLabels.LoadFailed),
            new Button
            {
                Text = EducationLabels.Retry,
                AutomationId = "substance:retry",
                Style = AppResources.StyleOf("SecondaryButton"),
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(async () => await LoadAsync()),
            });

    private static Border StateCard(string text) =>
        new()
        {
            Style = AppResources.StyleOf("Card"),
            Padding = new Thickness(16, 24),
            Content = new Label
            {
                Text = text,
                HorizontalTextAlignment = TextAlignment.Center,
                TextColor = AppResources.ColorOf("TextMuted"),
            },
        };

    private void Replace(params View[] children)
    {
        _body.Clear();

        foreach (var child in children)
        {
            _body.Add(child);
        }
    }
}
