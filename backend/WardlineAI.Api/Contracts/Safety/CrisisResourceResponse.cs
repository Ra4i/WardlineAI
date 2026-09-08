namespace WardlineAI.Api.Contracts.Safety;

public sealed record CrisisResourceResponse(
    string Id,
    string Name,
    string? Description,
    string? PhoneNumber,
    string? Url,
    string? Region);
