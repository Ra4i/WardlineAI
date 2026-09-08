namespace WardlineAI.Maui.Pages.Safety;

// The most safety-critical screen in the app. Two rules shape it entirely:
//
//   It must render even with nothing else set up — no trusted contact, no
//   Safe Mode, no network. Crisis resources are painted synchronously from
//   the bundled fallback the moment this page is constructed, before any
//   request has even started — see CrisisResourcesService.
//
//   Notification-trigger failure must never touch that display. Logging the
//   trigger (POST /sos-events) and refreshing the crisis-resource list from
//   the server both happen fire-and-forget in OnAppearing, fully independent
//   of each other and of what is already on screen.
//
// No confirmation dialog and no extra navigation: reaching this page — by the
// floating SOS button every screen carries — is the one tap TASK-024 asks
// for, and this page shows something useful before its own OnAppearing has
// even run.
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

        // This screen is the SOS button's own destination — drawing another
        // one over it, via the shared ControlTemplate every other page gets,
        // would help nobody. See App.xaml's SosOverlayTemplate.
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

        // Synchronous, at construction: the first frame this page ever draws
        // already has crisis resources on it.
        Render(CrisisResourcesService.BundledFallback);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        // Neither awaited nor allowed to affect the other: a failed refresh
        // leaves the bundled list on screen, and a failed log is simply a log
        // that did not happen — see the class comment.
        _ = RefreshCrisisResourcesAsync();
        _ = LogTriggerAsync();
    }

    private async Task RefreshCrisisResourcesAsync()
    {
        // CrisisResourcesService itself never throws and never returns
        // empty — see its own comment — so there is nothing to catch here.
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

    // The quick-dial itself. A phone that cannot place calls (a tablet, a
    // simulator) has nothing to hand this to — caught rather than crashing
    // the one screen that must never go down.
    private static async Task CallAsync(string phoneNumber)
    {
        try
        {
            await Launcher.Default.OpenAsync(new Uri($"tel:{phoneNumber}"));
        }
        catch (Exception)
        {
            // Nothing useful to show on the one screen that must stay up no
            // matter what — the number is still on screen to dial by hand.
        }
    }
}
