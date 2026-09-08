namespace WardlineAI.Api.Contracts.Safety;

// Deliberately does not carry crisis resources — GET /crisis-resources is its
// own call, so that endpoint's local-fallback story on the client never
// depends on this one succeeding. See TASK-024's "fully decoupled" rule.
public sealed record SosEventResponse(
    string Id,
    DateTimeOffset TriggeredAt,

    // True once a contact has actually been reached; false while pending,
    // not applicable, or failed — a caller wanting the detail behind that
    // reads NotificationStatus instead.
    bool ContactNotified,
    string NotificationStatus);
