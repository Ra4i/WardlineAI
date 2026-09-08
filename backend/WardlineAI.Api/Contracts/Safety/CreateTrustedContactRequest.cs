namespace WardlineAI.Api.Contracts.Safety;

public sealed record CreateTrustedContactRequest(
    string? Name,
    string? PhoneNumber,
    string? Email,
    string? Relationship,
    int? Priority);
