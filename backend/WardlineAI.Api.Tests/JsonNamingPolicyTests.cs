using System.Net.Http.Json;
using System.Text.Json;

namespace WardlineAI.Api.Tests;

public class JsonNamingPolicyTests
{
    [Fact]
    public async Task A_dto_with_no_JsonPropertyName_attributes_still_serializes_as_camelCase()
    {
        using var factory = new WardlineApiFactory();

        var response = await factory.CreateClient().GetAsync("/test-json-naming");
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        var propertyNames = new List<string>();
        foreach (var property in body.EnumerateObject())
        {
            propertyNames.Add(property.Name);
        }

        Assert.Equal(["taskId", "phoneNumber", "isCompleted", "entryDate"], propertyNames);
    }
}
