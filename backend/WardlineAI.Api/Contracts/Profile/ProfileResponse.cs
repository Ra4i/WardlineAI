namespace WardlineAI.Api.Contracts.Profile;

// Everything WardlineAI knows about a user: an opaque id and which of the three
// journeys they chose. Mode is null until they pick one.
public sealed record ProfileResponse(string UserId, string? Mode);
