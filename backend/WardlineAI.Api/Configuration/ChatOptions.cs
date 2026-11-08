using System.ComponentModel.DataAnnotations;

namespace WardlineAI.Api.Configuration;

// The companion chat's memory and context limits. The reply itself comes from
// the AI service's local model (POST /chat); see ChatTurnOrchestrator.
public class ChatOptions
{
    public const string SectionName = "Chat";

    // The conversation's latest messages, which are never summarized. Every
    // turn sends these and every older message the summary does not cover yet.
    [Range(2, 200)]
    public int HistoryWindow { get; set; } = 20;

    // Older messages are folded into the rolling summary once more than this
    // many have fallen out of the window unsummarized. Until then they are
    // sent as they are, so window plus threshold has to fit the model's
    // context (num_ctx): with 20 and 10, the 32-turn test's prompt peaked at
    // 5,666 of 8192 tokens.
    [Range(1, 1000)]
    public int SummarizeThreshold { get; set; } = 10;

    // A summary that fails or is rejected changes nothing, and the next turn
    // tries again, at most this many times in a row per conversation. Then
    // that conversation is left unsummarized until the API restarts: its
    // messages keep being sent, and only the AI service's fit to num_ctx
    // drops the oldest once they no longer fit.
    [Range(1, 20)]
    public int SummarizeMaxAttempts { get; set; } = 3;

    // At most this many messages go with a turn, however many are
    // unsummarized, so a conversation whose summary keeps failing cannot grow
    // the request past the AI service's limit (200 messages). Not fewer than
    // HistoryWindow (validated at startup).
    [Range(2, 200)]
    public int MaxPromptMessages { get; set; } = 60;

    // How many turns must pass before the soft crisis check-in can be added
    // again in the same conversation. Without it the check-in lands on nearly
    // every turn — on the held-out sets most ordinary messages fall in the
    // soft tier — which reads as nagging. A full-tier message or a
    // CrisisKeywords hit ignores this entirely: the 112 pointer has its own
    // cooldown (CrisisSafety.PointerCooldownTurns) and is never suppressed by
    // this one.
    [Range(1, 100)]
    public int SoftCheckInCooldownTurns { get; set; } = 6;

    // One /summarize call folds at most this many messages, and this many
    // characters of them, so the request always fits the model's context.
    [Range(1, 500)]
    public int SummarizeMaxMessages { get; set; } = 60;

    [Range(1000, 100_000)]
    public int SummarizeMaxChars { get; set; } = 10_000;

    // A stored summary longer than this is cut, so it cannot crowd out history.
    [Range(200, 10_000)]
    public int MaxSummaryChars { get; set; } = 4000;

    // Each message is cut to this length in a prompt; the stored message is untouched.
    [Range(100, 20_000)]
    public int MaxPromptMessageChars { get; set; } = 2000;

    // No first token within this long, and the turn is answered from the reply
    // bank instead. Covers a cold model load as well as a dead service.
    [Range(1, 600)]
    public int FirstTokenTimeoutSeconds { get; set; } = 30;

    // Once a reply has started, the longest pause allowed between two pieces of it.
    [Range(1, 600)]
    public int StreamIdleTimeoutSeconds { get; set; } = 30;

    [Range(1, 1800)]
    public int SummarizeTimeoutSeconds { get; set; } = 180;

    public bool SummariesEnabled { get; set; } = true;

    [Range(1, 10_000)]
    public int SummaryQueueCapacity { get; set; } = 500;

    // UserContextBuilder: how much of the user's own data a turn may carry.
    [Range(1, 100)]
    public int EmotionTrendMessages { get; set; } = 10;

    [Range(1, 20)]
    public int MaxPendingTasks { get; set; } = 5;

    [Range(1, 10)]
    public int MaxInsights { get; set; } = 3;

    [Range(1, 31)]
    public int DiaryWindowDays { get; set; } = 7;

    [Range(1, 10)]
    public int TopTriggers { get; set; } = 3;
}
