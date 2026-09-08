namespace WardlineAI.Maui.Tests;

public class SafeModeServiceTests
{
    [Fact]
    public async Task A_new_account_has_safe_mode_off()
    {
        var services = await SignedInAsync();

        var status = await services.SafeMode.GetStatusAsync();

        Assert.False(status.IsActive);
        Assert.Empty(status.TrustedContactIds);
    }

    [Fact]
    public async Task Activating_with_a_contact_turns_it_on()
    {
        var services = await SignedInAsync();
        var contact = await services.TrustedContacts.CreateAsync(
            new TrustedContactInput("Contact", "555-0100", null, null, null));

        var status = await services.SafeMode.ActivateAsync([contact.Id], 45);

        Assert.True(status.IsActive);
        Assert.Equal(45, status.InactivityThresholdMinutes);
        Assert.Equal([contact.Id], status.TrustedContactIds);
    }

    [Fact]
    public async Task Activating_with_no_contacts_is_refused()
    {
        var services = await SignedInAsync();

        await Assert.ThrowsAsync<HttpRequestException>(
            () => services.SafeMode.ActivateAsync([], null));
    }

    [Fact]
    public async Task Deactivating_turns_it_off()
    {
        var services = await SignedInAsync();
        var contact = await services.TrustedContacts.CreateAsync(
            new TrustedContactInput("Contact", "555-0100", null, null, null));

        await services.SafeMode.ActivateAsync([contact.Id], null);
        var status = await services.SafeMode.DeactivateAsync();

        Assert.False(status.IsActive);
    }

    // The rule TASK-023 states as plainly as it can be: no location writes
    // while Safe Mode is off.
    [Fact]
    public async Task A_location_post_while_inactive_is_refused()
    {
        var services = await SignedInAsync();

        await Assert.ThrowsAsync<HttpRequestException>(
            () => services.SafeMode.PostLocationAsync(1.0, 1.0));
    }

    [Fact]
    public async Task A_location_post_while_active_succeeds()
    {
        var services = await SignedInAsync();
        var contact = await services.TrustedContacts.CreateAsync(
            new TrustedContactInput("Contact", "555-0100", null, null, null));

        await services.SafeMode.ActivateAsync([contact.Id], null);

        await services.SafeMode.PostLocationAsync(1.0, 1.0);
    }

    [Fact]
    public async Task Settings_can_change_the_threshold_without_touching_contacts()
    {
        var services = await SignedInAsync();
        var contact = await services.TrustedContacts.CreateAsync(
            new TrustedContactInput("Contact", "555-0100", null, null, null));

        await services.SafeMode.ActivateAsync([contact.Id], 60);
        var status = await services.SafeMode.UpdateSettingsAsync(null, 15);

        Assert.Equal(15, status.InactivityThresholdMinutes);
        Assert.Equal([contact.Id], status.TrustedContactIds);
    }

    private static async Task<ClientHarness.Services> SignedInAsync()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        return services;
    }
}
