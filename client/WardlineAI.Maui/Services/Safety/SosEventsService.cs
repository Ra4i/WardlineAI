using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Safety;

public sealed class SosEventResult : IEquatable<SosEventResult>
{
    public string Id { get; init; }
    public DateTimeOffset TriggeredAt { get; init; }
    public bool ContactNotified { get; init; }
    public string NotificationStatus { get; init; }

    public SosEventResult(string id, DateTimeOffset triggeredAt, bool contactNotified, string notificationStatus)
    {
        Id = id;
        TriggeredAt = triggeredAt;
        ContactNotified = contactNotified;
        NotificationStatus = notificationStatus;
    }

    public bool Equals(SosEventResult? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Id, other.Id)
        && EqualityComparer<DateTimeOffset>.Default.Equals(TriggeredAt, other.TriggeredAt)
        && EqualityComparer<bool>.Default.Equals(ContactNotified, other.ContactNotified)
        && EqualityComparer<string>.Default.Equals(NotificationStatus, other.NotificationStatus);

    public override bool Equals(object? obj) => Equals(obj as SosEventResult);

    public override int GetHashCode() => HashCode.Combine(Id, TriggeredAt, ContactNotified, NotificationStatus);

    public override string ToString() =>
        $"SosEventResult {{ Id = {Id}, TriggeredAt = {TriggeredAt}, ContactNotified = {ContactNotified}, NotificationStatus = {NotificationStatus} }}";

    public static bool operator ==(SosEventResult? left, SosEventResult? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(SosEventResult? left, SosEventResult? right) => !(left == right);
}

// Logs the trigger for auditability, fully decoupled from the crisis-
// resources display TASK-024 requires — see SosPage, which renders crisis
// resources on its own and calls this without waiting for it, exactly the
// way the backend never blocks that request on notification delivery either.
public sealed class SosEventsService(WardlineApiClient api)
{
    // Null on any failure — a network error, a non-success response — rather
    // than throwing. A caller only ever uses the result to show an optional
    // "a contact has been notified" note; there is nothing else it should be
    // allowed to affect.
    public async Task<SosEventResult?> TriggerAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await api.Http.PostAsync("/sos-events", content: null, cancellationToken);

            return response.IsSuccessStatusCode
                ? await response.Content.ReadFromJsonAsync<SosEventResult>(cancellationToken)
                : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
