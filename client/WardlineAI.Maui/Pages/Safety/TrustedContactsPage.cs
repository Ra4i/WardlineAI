using WardlineAI.Maui.Controls;

namespace WardlineAI.Maui.Pages.Safety;

public sealed class TrustedContactsPage : ContentPage
{
    private readonly TrustedContactsService _contacts;
    private readonly IConsentStore _consent;
    private readonly SafeModeLifecycle _safeModeLifecycle;
    private readonly VerticalStackLayout _list = new() { Spacing = 12 };
    private readonly Button _addButton;

    private bool _busy;

    public TrustedContactsPage(
        TrustedContactsService contacts, IConsentStore consent, SafeModeLifecycle safeModeLifecycle)
    {
        _contacts = contacts;
        _consent = consent;
        _safeModeLifecycle = safeModeLifecycle;

        Title = SafetyLabels.ContactsTitle;
        Shell.SetNavBarIsVisible(this, true);

        _addButton = new Button
        {
            Text = SafetyLabels.AddContact,
            AutomationId = "trusted-contacts:add",
            Command = new Command(async () => await AddAsync()),
        };

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(16, 16, 16, 112),
                Spacing = 16,
                Children = { _addButton, _list },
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
            ShowContacts(await _contacts.ListAsync());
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

    private async Task AddAsync()
    {
        var consentRoute = TrustedContactsFlow.RouteBeforeAdding(_consent.HasConsented);

        if (consentRoute is not null)
        {
            await AppNavigator.GoAsync(consentRoute);
            return;
        }

        ShowForm(existing: null);
    }

    private void ShowForm(TrustedContact? existing)
    {
        _addButton.IsVisible = false;

        var name = FormEntry(existing?.Name, Keyboard.Default, "trusted-contacts:field:name");
        var phone = FormEntry(existing?.PhoneNumber, Keyboard.Telephone, "trusted-contacts:field:phone");
        var email = FormEntry(existing?.Email, Keyboard.Email, "trusted-contacts:field:email");
        var relationship = FormEntry(existing?.Relationship, Keyboard.Default, "trusted-contacts:field:relationship");

        var nameError = ErrorLabel("trusted-contacts:error:name");
        var phoneError = ErrorLabel("trusted-contacts:error:phone");
        var emailError = ErrorLabel("trusted-contacts:error:email");

        var save = new Button
        {
            Text = SafetyLabels.Save,
            AutomationId = "trusted-contacts:save",
        };

        save.Clicked += async (_, _) =>
        {
            var nameProblem = TrustedContactValidation.NameError(name.Text);
            var phoneProblem = TrustedContactValidation.PhoneError(phone.Text);
            var emailProblem = TrustedContactValidation.EmailError(email.Text);

            ShowError(nameError, nameProblem);
            ShowError(phoneError, phoneProblem);
            ShowError(emailError, emailProblem);

            if (nameProblem is not null || phoneProblem is not null || emailProblem is not null)
            {
                return;
            }

            var input = new TrustedContactInput(
                name.Text!.Trim(),
                phone.Text!.Trim(),
                (email.Text ?? string.Empty).Trim(),
                (relationship.Text ?? string.Empty).Trim(),
                existing?.Priority);

            await SaveAsync(existing, input);
        };

        var cancel = new Button
        {
            Text = SafetyLabels.Cancel,
            AutomationId = "trusted-contacts:cancel",
            Style = AppResources.StyleOf("SecondaryButton"),
            Command = new Command(async () => await LoadAsync()),
        };

        Show(new Border
        {
            Style = AppResources.StyleOf("Card"),
            Padding = new Thickness(20, 16),
            Content = new VerticalStackLayout
            {
                Spacing = 16,
                Children =
                {
                    Field(SafetyLabels.NamePrompt, name, nameError),
                    Field(SafetyLabels.PhonePrompt, phone, phoneError),
                    Field(SafetyLabels.EmailPrompt, email, emailError),
                    Field(SafetyLabels.RelationshipPrompt, relationship, null),
                    save,
                    cancel,
                },
            },
        });
    }

    private async Task SaveAsync(TrustedContact? existing, TrustedContactInput input)
    {
        try
        {
            if (existing is null)
            {
                await _contacts.CreateAsync(input);
            }
            else
            {
                await _contacts.UpdateAsync(existing.Id, input);
            }

            await LoadAsync();
        }
        catch (Exception)
        {
            await DisplayAlertAsync(SafetyLabels.ContactsTitle, SafetyLabels.SaveFailed, SafetyLabels.Cancel);
        }
    }

    private async Task DeleteAsync(TrustedContact contact)
    {
        var confirmed = await DisplayAlertAsync(
            SafetyLabels.DeleteTitle,
            string.Format(SafetyLabels.DeleteBody, contact.Name),
            SafetyLabels.DeleteContact,
            SafetyLabels.Cancel);

        if (!confirmed)
        {
            return;
        }

        try
        {
            await _contacts.DeleteAsync(contact.Id);

            // Deleting the last designated contact turns Safe Mode off on the
            // server; the banner and the location timer must not carry on.
            await _safeModeLifecycle.RefreshAsync();
            await LoadAsync();
        }
        catch (Exception)
        {
            await DisplayAlertAsync(SafetyLabels.ContactsTitle, SafetyLabels.DeleteFailed, SafetyLabels.Cancel);
        }
    }

    private static Entry FormEntry(string? text, Keyboard keyboard, string automationId) =>
        new BorderlessEntry { Text = text, Keyboard = keyboard, AutomationId = automationId };

    private static Label ErrorLabel(string automationId) =>
        new()
        {
            AutomationId = automationId,
            Style = AppResources.StyleOf("CaptionLabel"),
            TextColor = AppResources.ColorOf("Text"),
            IsVisible = false,
        };

    private static void ShowError(Label label, string? message)
    {
        label.Text = message;
        label.IsVisible = message is not null;
    }

    private static VerticalStackLayout Field(string label, Entry entry, Label? error)
    {
        var field = new VerticalStackLayout
        {
            Spacing = 6,
            Children =
            {
                new Label { Text = label, Style = AppResources.StyleOf("CaptionLabel"), FontAttributes = FontAttributes.Bold },
                new Border
                {
                    Style = AppResources.StyleOf("InputFrame"),
                    Content = entry,
                },
            },
        };

        if (error is not null)
        {
            field.Add(error);
        }

        return field;
    }

    private void ShowLoading()
    {
        _addButton.IsVisible = true;

        Show(new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center });
    }

    private void ShowError() =>
        Show(
            new Label
            {
                Text = SafetyLabels.LoadFailed,
                HorizontalTextAlignment = TextAlignment.Center,
            },
            new Button
            {
                Text = SafetyLabels.Retry,
                AutomationId = "trusted-contacts:retry",
                HorizontalOptions = LayoutOptions.Center,
                Command = new Command(async () => await LoadAsync()),
            });

    private void ShowContacts(IReadOnlyList<TrustedContact> contacts)
    {
        _addButton.IsVisible = true;

        if (contacts.Count == 0)
        {
            Show(
                new Label
                {
                    Text = SafetyLabels.NoContacts,
                    Style = AppResources.StyleOf("HeadingLabel"),
                    HorizontalTextAlignment = TextAlignment.Center,
                },
                new Label
                {
                    Text = SafetyLabels.NoContactsHint,
                    TextColor = AppResources.ColorOf("TextMuted"),
                    HorizontalTextAlignment = TextAlignment.Center,
                });

            return;
        }

        Show([.. contacts.Select(ContactCard)]);
    }

    private View ContactCard(TrustedContact contact)
    {
        var details = new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                new Label
                {
                    Text = contact.Name,
                    AutomationId = $"trusted-contacts:name:{contact.Id}",
                    Style = AppResources.StyleOf("HeadingLabel"),
                },
                new Label { Text = contact.PhoneNumber },
            },
        };

        if (!string.IsNullOrWhiteSpace(contact.Relationship))
        {
            details.Add(new Label { Text = contact.Relationship, Style = AppResources.StyleOf("CaptionLabel") });
        }

        var edit = new Button
        {
            Text = SafetyLabels.EditContact,
            AutomationId = $"trusted-contacts:edit:{contact.Id}",
            Style = AppResources.StyleOf("SecondaryButton"),
            Command = new Command(() => ShowForm(contact)),
        };

        var delete = new Button
        {
            Text = SafetyLabels.DeleteContact,
            AutomationId = $"trusted-contacts:delete:{contact.Id}",
            Style = AppResources.StyleOf("TextButton"),
            Command = new Command(async () => await DeleteAsync(contact)),
        };

        var actions = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
            },
            ColumnSpacing = 12,
        };

        actions.Add(edit, 0);
        actions.Add(delete, 1);

        return new Border
        {
            Style = AppResources.StyleOf("Card"),
            Padding = new Thickness(20, 16),
            Content = new VerticalStackLayout { Spacing = 12, Children = { details, actions } },
        };
    }

    private void Show(params IView[] children)
    {
        _list.Clear();

        foreach (var child in children)
        {
            _list.Add(child);
        }
    }
}
