using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

// The parents' peer-support room. Every limit that is a judgement call lives
// here so it can be changed without a release.
public class PeerChatOptions
{
    public const string SectionName = "PeerChat";

    // Off switch. When false every /peer-chat and /admin/peer-chat endpoint
    // answers 404 as if it did not exist, and the app hides the card.
    public bool Enabled { get; set; } = true;

    // Messages (and their reports) older than this are deleted by the
    // retention job.
    [Range(1, 365)]
    public int RetentionDays { get; set; } = 14;

    // How often the retention job looks. The job deletes by age, so running it
    // more often than needed costs one cheap query and changes nothing else.
    [Range(1, 1440)]
    public int SweepIntervalMinutes { get; set; } = 60;

    // Off in tests that must not have rows deleted behind their back.
    public bool RetentionJobEnabled { get; set; } = true;

    [Range(1, 2000)]
    public int MaxMessageLength { get; set; } = 500;

    // About one message every 3 seconds and at most 20 a minute, per person.
    // 0 turns the spacing off (the per-minute limit still applies).
    [Range(0, 60)]
    public int MinSecondsBetweenMessages { get; set; } = 3;

    [Range(1, 1000)]
    public int MessagesPerMinute { get; set; } = 20;

    // Distinct people who must report a message before it disappears.
    [Range(1, 100)]
    public int HideAfterReports { get; set; } = 3;

    // The most a poll returns: the last this many messages.
    [Range(1, 200)]
    public int PageSize { get; set; } = 50;
}
