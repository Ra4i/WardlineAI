using System.Net.Http.Json;
using System.Text.Json;

namespace WardlineAI.Api.Tests;

// Proves the global camelCase naming policy configured in Program.cs is
// actually wired into the real request pipeline, not just present in the DI
// container with no effect. See JsonNamingPolicyTestController: its DTO
// carries no [JsonPropertyName] attributes, so every key in this response can
// only be camelCase if the policy is genuinely applied to controller output.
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
