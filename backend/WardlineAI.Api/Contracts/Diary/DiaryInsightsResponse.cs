using System.Text.Json.Serialization;

namespace WardlineAI.Api.Contracts.Diary;

// What GET /diary-insights returns.
//
// Always a 200, never a 404. A person with no insights yet has not asked for
// something that does not exist — they have a diary that is too short to say
// anything about, which is an ordinary state on the way to a longer one. A 404
// would make the client treat the commonest case as an error.
public sealed record DiaryInsightsResponse(
    // "ok" or "not_enough_data" — see DiaryInsightStatuses. The client shows
    // something different for each, and the difference matters: "we have not
    // found a pattern" and "keep writing, there is not enough yet" are opposite
    // messages to someone three days into a diary.
    [property: JsonPropertyName("status")] string Status,

    // The statements themselves, newest reading, strongest first. Legitimately
    // empty on an "ok" status: a diary with no pattern in it is the ordinary
    // case, and filling the space with an invented one is the one thing this
    // feature must never do.
    [property: JsonPropertyName("insights")] IReadOnlyList<DiaryInsightResponse> Insights,

    // How many entries the reading was taken over, and how many are needed
    // before anything is claimed. Both come from the AI service, so the screen
    // can say "three more days" without holding its own copy of a threshold
    // neither it nor this backend decides.
    [property: JsonPropertyName("entryCount")] int EntryCount,
    [property: JsonPropertyName("minimumEntries")] int MinimumEntries,

    // When the reading was taken, or null if none ever has been.
    //
    // Sent because an insight is only as good as the window behind it: a
    // statement about someone's last three weeks, shown a month later, is about
    // weeks that have passed. The screen can say when it last looked.
    [property: JsonPropertyName("generatedAt")] DateTimeOffset? GeneratedAt);

public sealed record DiaryInsightResponse(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("statement")] string Statement,
    [property: JsonPropertyName("strategy")] string Strategy);
