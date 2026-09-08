using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.Safety;

// Mirrors the API's decrypted TrustedContactResponse. The client never sees,
// stores or logs the encrypted bytes — decryption happens once, server side,
// on the way into this response.
public sealed record TrustedContact(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("phoneNumber")] string PhoneNumber,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("relationship")] string? Relationship,
    [property: JsonPropertyName("priority")] int Priority,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset UpdatedAt);

// What the create and update calls send. The same shape serves both, exactly
// as CreateTrustedContactRequest and UpdateTrustedContactRequest do on the
// API: for an update, a null field means "leave alone", and an empty string
// for Email is the one documented way to clear it.
public sealed record TrustedContactInput(
    string? Name, string? PhoneNumber, string? Email, string? Relationship, int? Priority);
