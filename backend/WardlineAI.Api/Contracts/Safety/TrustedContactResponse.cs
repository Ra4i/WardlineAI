namespace WardlineAI.Api.Contracts.Safety;

// Decrypted for the caller who owns the row. Name, phone and email never
// appear anywhere else on the wire in plaintext — see TrustedContactsController.
public sealed record TrustedContactResponse(
    string Id,
    string Name,
    string PhoneNumber,
    string? Email,
    string? Relationship,
    int Priority,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
