namespace WardlineAI.Api.Entities.Diary;

using DiaryTagsEntity = WardlineAI.Api.Entities.DiaryTags;
using UserEntity = WardlineAI.Api.Entities.User;

// One day's diary entry: how it felt, how strong the urge was, whether they
// used, what set it off, and what helped.
//
// The table is still journal_entries — it is the row the initial schema
// reserved for exactly this — but the shape is now the recovery diary's rather
// than a generic note with a mood word on it.
//
// MULTIPLE ENTRIES PER DAY ARE ALLOWED. There is deliberately no unique index on
// (user_id, entry_date), for two reasons:
//
//   A craving is an event, not a daily average. Someone who nearly used at
//   eleven in the morning and again at midnight has had two things happen, and a
//   schema that forces them into one row loses the fact that matters most.
//
//   A refused write is worse than a duplicate row. On a flaky connection the
//   client retries, and a unique constraint turns a retry into an error the
//   person has to understand and resolve while holding a phone in a bad moment.
//
// The client's diary screen still defaults to editing today's most recent entry
// rather than starting a new one, so the ordinary path produces one entry a day
// without the schema insisting on it. TASK-015 and TASK-016 should therefore
// read entries as a stream of events and aggregate by day themselves; the API's
// list endpoint returns them newest first for exactly that.
public class JournalEntry
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    // The day this entry is about, stamped by the server in UTC.
    //
    // Not taken from the client: a date the caller chooses is a date the caller
    // can backdate, and "same-day edit only" would then mean nothing. The cost
    // is that someone writing just after local midnight may see their entry
    // filed under the previous UTC day. Per-user timezones are the fix, and they
    // belong with a change that adds a timezone to the profile — not with a
    // client-supplied date that quietly reopens history.
    public DateOnly EntryDate { get; set; }

    // How the day felt, on the scale in DiaryScales.
    public int Mood { get; set; }

    // How strong the urge was, on the scale in DiaryScales.
    public int Craving { get; set; }

    // Whether they used today.
    //
    // Not nullable, and deliberately blunt. This is the question the diary
    // exists to ask, and an entry that leaves it unanswered is one TASK-015
    // cannot count. The client asks it as a plain yes/no with no default
    // selected, so the value here is always one the person actually chose.
    public bool UsedToday { get; set; }

    // What set it off, and what helped. Both jsonb tag lists — see DiaryTags.
    public DiaryTagsEntity Triggers { get; set; } = DiaryTagsEntity.Empty;
    public DiaryTagsEntity WhatHelped { get; set; } = DiaryTagsEntity.Empty;

    // Anything that did not fit a tag. Optional, and nothing reads it: it is
    // there because a diary people cannot write in their own words is not a
    // diary, and the analysis features are built on the tags instead.
    public string? Note { get; set; }

    // The client's own id for this entry, or null for one created without.
    //
    // This is what makes writing a diary entry safe to retry. The client
    // generates it once when the draft is started, so the request that timed
    // out and the request that replaces it carry the same value: the server
    // recognises the second as the first and returns the row it already has,
    // instead of storing the same evening twice.
    //
    // It has to exist because duplicates are otherwise legal here — see the
    // note on multiple entries per day above. Without an idempotency key a
    // retried write is indistinguishable from a genuine second entry, and the
    // schema has no grounds to reject either.
    public string? ClientEntryId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public UserEntity User { get; set; } = null!;

    // How long after the fact an entry may still be corrected.
    //
    // Same-day only. A diary whose past can be rewritten is not a record of what
    // happened, it is a record of what someone later preferred — and the whole
    // value of the thing to TASK-015, and to the person reading their own
    // history back, rests on it being the former.
    //
    // Editing is judged on the entry's own date against today, so an entry made
    // at 23:58 stops being editable at midnight. That is abrupt, and it is the
    // right way round: the alternative is a rolling window in which yesterday is
    // quietly still open.
    public bool IsEditableOn(DateOnly today) => EntryDate == today;
}
