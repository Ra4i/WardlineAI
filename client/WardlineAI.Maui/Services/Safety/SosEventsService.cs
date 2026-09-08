using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.Safety;

public sealed record SosEventResult(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("triggeredAt")] DateTimeOffset TriggeredAt,
    [property: JsonPropertyName("contactNotified")] bool ContactNotified,
    [property: JsonPropertyName("notificationStatus")] string NotificationStatus);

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
