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

public sealed class SosEventsService(WardlineApiClient api)
{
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
