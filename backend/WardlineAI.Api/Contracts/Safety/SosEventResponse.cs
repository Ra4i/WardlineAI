namespace WardlineAI.Api.Contracts.Safety;

public sealed class SosEventResponse : IEquatable<SosEventResponse>
{
    public string Id { get; init; }
    public DateTimeOffset TriggeredAt { get; init; }

    public bool ContactNotified { get; init; }
    public string NotificationStatus { get; init; }

    public SosEventResponse(string id, DateTimeOffset triggeredAt, bool contactNotified, string notificationStatus)
    {
        Id = id;
        TriggeredAt = triggeredAt;
        ContactNotified = contactNotified;
        NotificationStatus = notificationStatus;
    }

    public bool Equals(SosEventResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Id, other.Id)
        && EqualityComparer<DateTimeOffset>.Default.Equals(TriggeredAt, other.TriggeredAt)
        && EqualityComparer<bool>.Default.Equals(ContactNotified, other.ContactNotified)
        && EqualityComparer<string>.Default.Equals(NotificationStatus, other.NotificationStatus);

    public override bool Equals(object? obj) => Equals(obj as SosEventResponse);

    public override int GetHashCode() => HashCode.Combine(Id, TriggeredAt, ContactNotified, NotificationStatus);

    public override string ToString() =>
        $"SosEventResponse {{ Id = {Id}, TriggeredAt = {TriggeredAt}, ContactNotified = {ContactNotified}, "
        + $"NotificationStatus = {NotificationStatus} }}";

    public static bool operator ==(SosEventResponse? left, SosEventResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(SosEventResponse? left, SosEventResponse? right) => !(left == right);
}
