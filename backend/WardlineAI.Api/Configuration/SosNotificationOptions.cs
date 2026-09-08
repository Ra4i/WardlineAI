using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

// How SOS notification delivery retries, and how much may be queued.
//
// TASK-025's own rule: bounded, not infinite. Three attempts with a doubling
// backoff is enough to ride out a provider hiccup without turning a permanent
// failure — a bad phone number, a provider outage — into a delivery that
// keeps a background worker busy for minutes over one SOS trigger.
public class SosNotificationOptions
{
    public const string SectionName = "SosNotification";

    // Whether the background worker drains the queue at all. Off leaves
    // sos_events rows created with NotificationStatus staying Pending
    // forever, which is a deliberate, visible "not wired up" rather than a
    // silent one — see AddWardlineSosNotifications.
    public bool Enabled { get; set; } = true;

    [Range(1, 10)]
    public int MaxAttempts { get; set; } = 3;

    // The wait before the second SMS attempt, in seconds; doubles each retry
    // after that. Zero in tests, so a permanent-failure scenario does not
    // spend real wall-clock time on backoff it has no use for.
    [Range(0, 300)]
    public int InitialBackoffSeconds { get; set; } = 2;

    [Range(1, 10)]
    public int BackoffMultiplier { get; set; } = 2;

    // How many SOS events may be waiting for notification at once. Generous
    // relative to expected volume — SOS triggers are rare by nature — so
    // overflow is implausible rather than merely unlikely.
    [Range(1, 100000)]
    public int QueueCapacity { get; set; } = 500;
}
