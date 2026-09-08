namespace WardlineAI.Maui.Tests;

public class TrustedContactsServiceTests
{
    [Fact]
    public async Task A_new_account_has_no_contacts()
    {
        var services = await SignedInAsync();

        Assert.Empty(await services.TrustedContacts.ListAsync());
    }

    [Fact]
    public async Task Creating_a_contact_returns_it_and_it_appears_in_the_list()
    {
        var services = await SignedInAsync();

        var created = await services.TrustedContacts.CreateAsync(
            new TrustedContactInput("Jordan", "555-0100", "jordan@example.com", "Sibling", null));

        Assert.Equal("Jordan", created.Name);
        Assert.Equal("555-0100", created.PhoneNumber);

        var list = await services.TrustedContacts.ListAsync();
        Assert.Single(list);
        Assert.Equal(created.Id, list[0].Id);
    }

    [Fact]
    public async Task Updating_a_contact_leaves_unspecified_fields_alone()
    {
        var services = await SignedInAsync();

        var created = await services.TrustedContacts.CreateAsync(
            new TrustedContactInput("Original", "555-0100", null, "Friend", null));

        var updated = await services.TrustedContacts.UpdateAsync(
            created.Id, new TrustedContactInput(null, null, null, null, 2));

        Assert.Equal("Original", updated.Name);
        Assert.Equal("555-0100", updated.PhoneNumber);
        Assert.Equal("Friend", updated.Relationship);
        Assert.Equal(2, updated.Priority);
    }

    [Fact]
    public async Task Deleting_a_contact_removes_it_from_the_list()
    {
        var services = await SignedInAsync();

        var created = await services.TrustedContacts.CreateAsync(
            new TrustedContactInput("Gone Soon", "555-0100", null, null, null));

        await services.TrustedContacts.DeleteAsync(created.Id);

        Assert.Empty(await services.TrustedContacts.ListAsync());
    }

    private static async Task<ClientHarness.Services> SignedInAsync()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        return services;
    }
}
