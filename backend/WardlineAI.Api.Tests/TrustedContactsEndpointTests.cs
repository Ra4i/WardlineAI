using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class TrustedContactsEndpointTests(PostgresFixture fixture)
{
    private WardlineApiFactory CreateFactory() => new(connectionString: fixture.ConnectionString);

    [Fact]
    public async Task Creating_a_contact_returns_it_decrypted()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PostAsJsonAsync("/trusted-contacts", new
        {
            name = "Jordan Alvarez",
            phoneNumber = "+1 555-0100",
            relationship = "Sibling",
            priority = 1,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<TrustedContactResponse>();
        Assert.Equal("Jordan Alvarez", created!.Name);
        Assert.Equal("+1 555-0100", created.PhoneNumber);
        Assert.Equal("Sibling", created.Relationship);
        Assert.Equal(1, created.Priority);
    }

    [Fact]
    public async Task Stored_contact_info_is_encrypted_and_reads_back_correctly()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PostAsJsonAsync("/trusted-contacts", new
        {
            name = "Priya Shah",
            phoneNumber = "+1 555-0199",
        });

        var created = await response.Content.ReadFromJsonAsync<TrustedContactResponse>();

        await using var context = fixture.CreateContext();
        var stored = await context.TrustedContacts.SingleAsync(
            contact => contact.Id == Guid.Parse(created!.Id));

        Assert.DoesNotContain(
            "Priya", System.Text.Encoding.Latin1.GetString(stored.EncryptedName), StringComparison.Ordinal);
        Assert.DoesNotContain(
            "555-0199",
            System.Text.Encoding.Latin1.GetString(stored.EncryptedPhoneNumber),
            StringComparison.Ordinal);

        var reread = await client.GetFromJsonAsync<TrustedContactResponse>($"/trusted-contacts/{created!.Id}");
        Assert.Equal("Priya Shah", reread!.Name);
        Assert.Equal("+1 555-0199", reread.PhoneNumber);
    }

    // No email field exists any more: a client that still sends one is not
    // refused, but nothing is stored and nothing comes back.
    [Fact]
    public async Task A_contact_carries_no_email_in_or_out()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PostAsJsonAsync(
            "/trusted-contacts",
            new { name = "Jordan", phoneNumber = "+359 88 123 4567", email = "jordan@example.com" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.False(body.RootElement.TryGetProperty("email", out _));
        Assert.DoesNotContain("example.com", body.RootElement.GetRawText());
    }

    [Fact]
    public async Task List_returns_contacts_ordered_by_priority()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var low = await client.PostAsJsonAsync(
            "/trusted-contacts", new { name = "Low", phoneNumber = "555-0111", priority = 5 });
        var high = await client.PostAsJsonAsync(
            "/trusted-contacts", new { name = "High", phoneNumber = "555-0222", priority = 0 });

        low.EnsureSuccessStatusCode();
        high.EnsureSuccessStatusCode();

        var contacts = await client.GetFromJsonAsync<List<TrustedContactResponse>>("/trusted-contacts");

        Assert.Equal(["High", "Low"], contacts!.Select(c => c.Name));
    }

    [Theory]
    [InlineData(null, "555-0100")]
    [InlineData("", "555-0100")]
    [InlineData("Name", null)]
    [InlineData("Name", "")]
    [InlineData("Name", "abc")]
    [InlineData("Name", "---")]
    public async Task Malformed_contact_info_is_rejected(string? name, string? phoneNumber)
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PostAsJsonAsync(
            "/trusted-contacts", new { name, phoneNumber });

        await AssertBadRequestShapeAsync(response);
    }

    [Fact]
    public async Task A_partial_update_leaves_other_fields_alone()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PostAsJsonAsync(
            "/trusted-contacts", new { name = "Original", phoneNumber = "555-0100", relationship = "Friend" });
        var created = await response.Content.ReadFromJsonAsync<TrustedContactResponse>();

        var updateResponse = await client.PatchAsJsonAsync(
            $"/trusted-contacts/{created!.Id}", new { priority = 3 });
        var updated = await updateResponse.Content.ReadFromJsonAsync<TrustedContactResponse>();

        Assert.Equal("Original", updated!.Name);
        Assert.Equal("555-0100", updated.PhoneNumber);
        Assert.Equal("Friend", updated.Relationship);
        Assert.Equal(3, updated.Priority);
    }

    [Fact]
    public async Task An_update_with_a_malformed_phone_number_is_rejected_and_changes_nothing()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PostAsJsonAsync(
            "/trusted-contacts", new { name = "A", phoneNumber = "555-0100" });
        var created = await response.Content.ReadFromJsonAsync<TrustedContactResponse>();

        var updateResponse = await client.PatchAsJsonAsync(
            $"/trusted-contacts/{created!.Id}", new { phoneNumber = "abc" });

        await AssertBadRequestShapeAsync(updateResponse);

        var reread = await client.GetFromJsonAsync<TrustedContactResponse>($"/trusted-contacts/{created.Id}");
        Assert.Equal("555-0100", reread!.PhoneNumber);
    }

    [Fact]
    public async Task Deleting_a_contact_removes_it()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PostAsJsonAsync(
            "/trusted-contacts", new { name = "Gone Soon", phoneNumber = "555-0100" });
        var created = await response.Content.ReadFromJsonAsync<TrustedContactResponse>();

        var deleteResponse = await client.DeleteAsync($"/trusted-contacts/{created!.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var getResponse = await client.GetAsync($"/trusted-contacts/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task Contacts_are_scoped_to_the_user_that_created_them()
    {
        using var factory = CreateFactory();

        var owner = await CreateSignedInClientAsync(factory);
        var stranger = await CreateSignedInClientAsync(factory);

        var response = await owner.PostAsJsonAsync(
            "/trusted-contacts", new { name = "Private", phoneNumber = "555-0100" });
        var created = await response.Content.ReadFromJsonAsync<TrustedContactResponse>();

        var strangerGet = await stranger.GetAsync($"/trusted-contacts/{created!.Id}");
        Assert.Equal(HttpStatusCode.NotFound, strangerGet.StatusCode);

        var strangerList = await stranger.GetFromJsonAsync<List<TrustedContactResponse>>("/trusted-contacts");
        Assert.Empty(strangerList!);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task Trusted_contacts_require_a_session(string method)
    {
        using var factory = CreateFactory();

        var response = await factory.CreateClient().SendAsync(
            new HttpRequestMessage(new HttpMethod(method), "/trusted-contacts"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static async Task<HttpClient> CreateSignedInClientAsync(WardlineApiFactory factory)
    {
        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        return client;
    }

    private static async Task AssertBadRequestShapeAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        var error = payload.GetProperty("error");

        Assert.Contains(error.GetProperty("code").GetString(), new[] { "validation_error", "bad_request" });
        Assert.NotEmpty(error.GetProperty("message").GetString()!);
    }
}
