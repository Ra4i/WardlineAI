using System.Text.Json.Serialization;

namespace WardlineAI.Api.Services.Chat;

// The AI service's POST /chat and POST /summarize wire contracts. The service
// is stateless: everything a reply may draw on travels in the request.

public sealed record ChatTurnMessage(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("content")] string Content);

public sealed record ChatReplyRequest(
    [property: JsonPropertyName("emotionTag")] string? EmotionTag,
    // The classifier's soft crisis tier: the AI service adds one gentle
    // check-in line to the system prompt and nothing else. Never set together
    // with a crisis-risk EmotionTag — that is the full tier, which carries the
    // 112 pointer instead.
    [property: JsonPropertyName("softCrisis")] bool SoftCrisis,
    [property: JsonPropertyName("summary")] string? Summary,
    [property: JsonPropertyName("context")] UserContext Context,
    [property: JsonPropertyName("messages")] IReadOnlyList<ChatTurnMessage> Messages);

// What the app knows about the user, for the model to draw on when relevant.
// Every field may be null, meaning "not available yet"; nothing is ever
// estimated or filled in. Aggregates and preset tags only: no diary note, no
// typed tag and no questionnaire answer is ever part of it.
public sealed record UserContext(
    [property: JsonPropertyName("mode")] string? Mode,
    [property: JsonPropertyName("riskLevel")] string? RiskLevel = null,
    [property: JsonPropertyName("pendingTasksToday")] IReadOnlyList<string>? PendingTasksToday = null,
    [property: JsonPropertyName("diaryWeek")] DiaryWeekContext? DiaryWeek = null,
    [property: JsonPropertyName("insights")] IReadOnlyList<string>? Insights = null,
    [property: JsonPropertyName("emotionTrend")] IReadOnlyList<string>? EmotionTrend = null,
    [property: JsonPropertyName("streakDays")] int? StreakDays = null,
    [property: JsonPropertyName("riskPrediction")] string? RiskPrediction = null);

public sealed record DiaryWeekContext(
    [property: JsonPropertyName("entries")] int Entries,
    [property: JsonPropertyName("averageMood")] double? AverageMood,
    [property: JsonPropertyName("averageCraving")] double? AverageCraving,
    [property: JsonPropertyName("daysUsed")] int? DaysUsed,
    [property: JsonPropertyName("topTriggers")] IReadOnlyList<string>? TopTriggers);

public sealed record SummarizeRequest(
    [property: JsonPropertyName("previousSummary")] string? PreviousSummary,
    [property: JsonPropertyName("messages")] IReadOnlyList<ChatTurnMessage> Messages);

public sealed record SummarizeResult([property: JsonPropertyName("summary")] string? Summary);

// One NDJSON line of POST /chat's streamed reply.
public sealed record ChatStreamLine(
    [property: JsonPropertyName("delta")] string? Delta,
    [property: JsonPropertyName("done")] bool Done,
    [property: JsonPropertyName("error")] string? Error);

// Nothing was streamed: the model is down, missing, refused, or too slow to
// start. The turn can still be answered another way.
public sealed class ChatReplyUnavailableException(string reason) : Exception(reason);

// The reply had started streaming and then broke off.
public sealed class ChatReplyInterruptedException(string reason) : Exception(reason);
