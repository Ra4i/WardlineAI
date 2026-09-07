namespace WardlineAI.Api.Entities.Diary;

using UserEntity = WardlineAI.Api.Entities.User;

// What the AI service last noticed in someone's diary.
//
// One row per user, replaced each time the analysis runs. Insights are a
// *current reading* rather than a history: a statement about someone's last
// three weeks stops being true as those weeks pass, and keeping the old ones
// would leave the screen able to show a pattern that has since gone. GeneratedAt
// is what makes a superseded reading recognisable — anything older than the
// refresh interval is stale and gets recomputed.
//
// Nothing here is derived on read. The screen shows what was stored, because the
// alternative is analysing a fortnight of diary while someone waits for a page,
// and because analysis is deliberately asynchronous to everything else the diary
// does — see DiaryInsightsService.
public class DiaryInsights
{
    public Guid Id { get; set; }

    // Unique: one current reading per person. Enforced by an index, so two
    // analyses racing to store a result cannot leave two rows behind and make
    // "current insights" a question with two answers.
    public Guid UserId { get; set; }

    // Whether there was enough diary to say anything at all — see
    // DiaryInsightStatuses. Stored rather than inferred from an empty list,
    // because "we looked and found nothing" and "there is not enough diary yet"
    // are different facts and the screen says something different for each.
    public string Status { get; set; } = DiaryInsightStatuses.NotEnoughData;

    // How many entries the analysis read, and how many it needs.
    //
    // Both come back from the AI service, which owns the threshold. They are
    // stored so the client can say how much is left without this backend or the
    // app holding its own copy of a number neither of them decides.
    public int EntryCount { get; set; }
    public int MinimumEntries { get; set; }

    // The statements themselves, as jsonb. Empty on a not-enough-data reading,
    // and legitimately empty on an ok one too: a diary with no pattern in it is
    // the ordinary case, and inventing one to fill the screen is the single
    // thing this feature must never do.
    public DiaryInsightSet Insights { get; set; } = DiaryInsightSet.Empty;

    // When this reading was produced. The whole reason the row exists in this
    // shape: a reading is only as good as the window it was taken over, and
    // without this there is no way to tell a current one from a month-old one.
    public DateTimeOffset GeneratedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public UserEntity User { get; set; } = null!;

    // Whether this reading is old enough to be worth taking again.
    //
    // Time-based rather than entry-based, because a person who stops writing
    // should not be shown a fortnight-old reading forever — the window it was
    // taken over has moved on even though nothing new arrived.
    public bool IsStaleAt(DateTimeOffset now, TimeSpan interval) =>
        GeneratedAt <= now - interval;
}

// Whether the AI service had enough diary to look at.
public static class DiaryInsightStatuses
{
    // Enough entries to analyse, whether or not anything was found.
    public const string Ok = "ok";

    // Fewer entries than the AI service needs. The client says so in words and
    // shows no statements — never a fabricated pattern to fill the space, and
    // never a blank screen that reads as a broken feature.
    public const string NotEnoughData = "not_enough_data";

    public static readonly string[] All = [Ok, NotEnoughData];

    // Whether a status is one this backend can store. A status it has never
    // heard of would otherwise be written straight through and read back later
    // by a screen that has no idea what to do with it.
    public static bool IsKnown(string? status) => All.Contains(status);
}
