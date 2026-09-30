namespace WardlineAI.Maui.Pages.Safety;

public sealed class SosPage : ContentPage
{
    private readonly CrisisResourcesService _crisisResources;
    private readonly SosEventsService _sosEvents;
    private readonly VerticalStackLayout _body = new() { Spacing = 16 };

    public SosPage(CrisisResourcesService crisisResources, SosEventsService sosEvents)
    {
        _crisisResources = crisisResources;
        _sosEvents = sosEvents;

        Title = ScreenLabels.Sos;
        Shell.SetNavBarIsVisible(this, true);

        ControlTemplate = null;

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(24),
                Spacing = 20,
                Children = { Header(), _body },
            },
        };

        Render(CrisisResourcesService.BundledFallback);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        _ = RefreshCrisisResourcesAsync();
        _ = LogTriggerAsync();
    }

    private async Task RefreshCrisisResourcesAsync()
    {
        Render(await _crisisResources.GetAsync());
    }

    private async Task LogTriggerAsync() => await _sosEvents.TriggerAsync();

    private static VerticalStackLayout Header() => new()
    {
        Spacing = 8,
        Children =
        {
            new Label
            {
                Text = "Спешна помощ",
                FontSize = 28,
                FontAttributes = FontAttributes.Bold,
            },
            new Label
            {
                Text = "Обади се на едно от следните, или на спешния номер за твоята страна.",
                FontSize = 15,
            },
        },
    };

    private void Render(IReadOnlyList<CrisisResource> resources)
    {
        _body.Clear();

        foreach (var resource in resources)
        {
            _body.Add(ResourceCard(resource));
        }
    }

    private static View ResourceCard(CrisisResource resource)
    {
        var lines = new VerticalStackLayout
        {
            Spacing = 6,
            Children =
            {
                new Label
                {
                    Text = resource.Name,
                    AutomationId = $"sos:name:{resource.Id}",
                    FontSize = 18,
                    FontAttributes = FontAttributes.Bold,
                },
            },
        };

        if (!string.IsNullOrWhiteSpace(resource.Description))
        {
            lines.Add(new Label { Text = resource.Description, FontSize = 14, Opacity = 0.85 });
        }

        if (!string.IsNullOrWhiteSpace(resource.PhoneNumber))
        {
            lines.Add(new Button
            {
                Text = $"Обади се: {resource.PhoneNumber}",
                AutomationId = $"sos:call:{resource.Id}",
                Command = new Command(async () => await CallAsync(resource.PhoneNumber!)),
            });
        }

        return new Border
        {
            Padding = new Thickness(16),
            StrokeThickness = 1,
            Stroke = Color.FromArgb("#40808080"),
            Content = lines,
        };
    }

    private static async Task CallAsync(string phoneNumber)
    {
        try
        {
            await Launcher.Default.OpenAsync(new Uri($"tel:{phoneNumber}"));
        }
        catch (Exception)
        {
        }
    }
}
