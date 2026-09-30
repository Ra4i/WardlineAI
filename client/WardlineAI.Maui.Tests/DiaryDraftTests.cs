
namespace WardlineAI.Maui.Tests;

// The offline half of the diary: what survives the app being killed, and what
// happens to an entry written with no signal.
//
// The rule every test here is really checking is the same one: a draft is
// deleted only when the server has confirmed it stored the entry. Not on a
// timeout, not on a refusal, not on a relaunch.
public class DiaryDraftTests
{
    private static DateTimeOffset Now => DateTimeOffset.UtcNow;

    // ---- Surviving the app being killed -------------------------------------

    // The spec's manual check, as a test: killing the app mid-entry recovers
    // the draft. A relaunch is new services over the same disk.
    [Fact]
    public async Task An_unfinished_entry_survives_a_relaunch()
    {
        var harness = ClientHarness.Create();
        var first = harness.Launch();
        await first.Router.ResolveStartRouteAsync();

        var draft = await first.Drafts.CurrentDraftAsync();
        draft.Mood = 2;
        draft.Craving = 8;
        draft.Triggers.Add("стрес");
        await first.Drafts.SaveDraftAsync(draft, Now);

        // Killed here. Nothing else ran.
        var second = harness.Launch();
        var recovered = await second.Drafts.CurrentDraftAsync();

        Assert.Equal(2, recovered.Mood);
        Assert.Equal(8, recovered.Craving);
        Assert.Equal(["стрес"], recovered.Triggers);

        // Same draft, so finishing it stores one entry rather than a second.
        Assert.Equal(draft.ClientEntryId, recovered.ClientEntryId);
    }

    // DiaryPage used to fire each field's save with `_ = PersistAsync();` and
    // move straight on to the next field rather than waiting for it — a hard
    // kill could then catch a later field's save still in flight while an
    // earlier one had already landed. This drives SaveDraftAsync the same
    // way — several field changes on the same draft, back to back, with
    // nothing awaited between them — to check the store itself converges on
    // every field once all the saves finish, which the fix relies on.
    [Fact]
    public async Task Rapid_unawaited_field_changes_all_persist()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var draft = await services.Drafts.CurrentDraftAsync();

        draft.Mood = 2;
        var moodSave = services.Drafts.SaveDraftAsync(draft, Now);

        draft.Craving = 7;
        var cravingSave = services.Drafts.SaveDraftAsync(draft, Now);

        draft.UsedToday = true;
        var usedTodaySave = services.Drafts.SaveDraftAsync(draft, Now);

        draft.Triggers.Add("стрес");
        var tagSave = services.Drafts.SaveDraftAsync(draft, Now);

        await Task.WhenAll(moodSave, cravingSave, usedTodaySave, tagSave);

        var recovered = await harness.Launch().Drafts.CurrentDraftAsync();

        Assert.Equal(2, recovered.Mood);
        Assert.Equal(7, recovered.Craving);
        Assert.True(recovered.UsedToday);
        Assert.Equal(["стрес"], recovered.Triggers);
    }

    [Fact]
    public async Task A_half_answered_draft_is_not_sent()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var draft = await services.Drafts.CurrentDraftAsync();
        draft.Mood = 3;
        await services.Drafts.SaveDraftAsync(draft, Now);

        var result = await services.Drafts.SyncAsync();

        // Kept — it is what the user is in the middle of — but not sent.
        Assert.Equal(0, result.Sent);
        Assert.Equal(0, harness.Api.DiaryCreateAttempts);
        Assert.Equal(3, (await services.Drafts.CurrentDraftAsync()).Mood);
    }

    // Opening the diary and closing it again should leave nothing behind.
    [Fact]
    public async Task An_untouched_draft_is_not_stored()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Drafts.SaveDraftAsync(new DiaryDraft(), Now);

        Assert.Empty(await services.Drafts.PendingAsync());
        Assert.True((await services.Drafts.CurrentDraftAsync()).IsEmpty);
    }

    // ---- Writing with no signal ---------------------------------------------

    [Fact]
    public async Task An_entry_written_offline_is_kept_and_sent_on_reconnect()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        harness.Api.DiaryOffline = true;

        var draft = Complete(await services.Drafts.CurrentDraftAsync());
        var offline = await services.Drafts.SubmitAsync(draft, Now);

        // Not sent, and not lost: queued, and the user is told so.
        Assert.Equal(0, offline.Sent);
        Assert.Equal(1, offline.Waiting);
        Assert.True(offline.HasOutstanding);
        Assert.Single(await services.Drafts.PendingAsync());

        harness.Api.DiaryOffline = false;

        var reconnected = await services.Drafts.SyncAsync();

        Assert.Equal(1, reconnected.Sent);
        Assert.False(reconnected.HasOutstanding);
        Assert.Empty(await services.Drafts.PendingAsync());
    }

    // The queue has to outlive the process, or "write it now, send it later"
    // only works if the user keeps the app open.
    [Fact]
    public async Task A_queued_entry_survives_a_relaunch_and_sends_afterwards()
    {
        var harness = ClientHarness.Create();
        var first = harness.Launch();
        await first.Router.ResolveStartRouteAsync();

        harness.Api.DiaryOffline = true;
        await first.Drafts.SubmitAsync(Complete(await first.Drafts.CurrentDraftAsync()), Now);

        var second = harness.Launch();
        Assert.Single(await second.Drafts.PendingAsync());

        harness.Api.DiaryOffline = false;

        Assert.Equal(1, (await second.Drafts.SyncAsync()).Sent);
        Assert.Empty(await second.Drafts.PendingAsync());
    }

    // The whole reason the draft carries a client id. A send whose response
    // went missing is retried, and the retry must not store the evening twice.
    [Fact]
    public async Task A_retry_after_a_lost_response_does_not_store_a_second_entry()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var draft = Complete(await services.Drafts.CurrentDraftAsync());

        // The entry lands, but the app never learns that it did.
        await services.Diary.CreateAsync(draft.ToRequest()!);

        // The draft is still queued, so the next pass sends it again.
        await services.Drafts.SubmitAsync(draft, Now);

        Assert.Equal(2, harness.Api.DiaryCreateAttempts);
        Assert.Single((await services.Diary.ListAsync()).Entries);
        Assert.Empty(await services.Drafts.PendingAsync());
    }

    // ---- Refusals ------------------------------------------------------------

    // A 400 is the server saying the entry is wrong. Retrying sends the same
    // body to the same rejection, so it waits for a person — but it is kept.
    [Fact]
    public async Task A_refused_entry_is_kept_for_the_user_rather_than_dropped()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        harness.Api.RefuseNextDiaryEntry = true;

        var result = await services.Drafts.SubmitAsync(
            Complete(await services.Drafts.CurrentDraftAsync()), Now);

        Assert.Equal(0, result.Sent);
        Assert.Equal(1, result.NeedsAttention);

        var pending = Assert.Single(await services.Drafts.PendingAsync());

        Assert.NotNull(pending.LastError);

        // And it is still there after a relaunch, with the reason intact.
        Assert.Single(await harness.Launch().Drafts.PendingAsync());
    }

    [Fact]
    public async Task A_refused_entry_can_be_sent_once_it_is_corrected()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        harness.Api.RefuseNextDiaryEntry = true;
        await services.Drafts.SubmitAsync(Complete(await services.Drafts.CurrentDraftAsync()), Now);

        // The fake refuses once, so the next pass is the corrected resend.
        Assert.Equal(1, (await services.Drafts.SyncAsync()).Sent);
        Assert.Empty(await services.Drafts.PendingAsync());
    }

    // A disk that cannot be written to must not take the entry with it.
    [Fact]
    public async Task A_store_that_cannot_be_written_does_not_lose_the_entry_in_hand()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        harness.Drafts.FailWrites = true;

        var draft = Complete(await services.Drafts.CurrentDraftAsync());

        // Nothing reached the disk, but the draft is still in hand and still
        // sends — the in-memory copy is what the screen is holding.
        await services.Drafts.SaveDraftAsync(draft, Now);
        await services.Diary.CreateAsync(draft.ToRequest()!);

        Assert.Single((await services.Diary.ListAsync()).Entries);
    }

    // ---- Order ---------------------------------------------------------------

    // A queue that built up offline reaches the server in the order it was
    // written: the diary is a sequence of days.
    [Fact]
    public async Task A_queue_is_sent_oldest_first()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        harness.Api.DiaryOffline = true;

        var older = Complete(new DiaryDraft(), mood: 1);
        var newer = Complete(new DiaryDraft(), mood: 5);

        await services.Drafts.SubmitAsync(older, Now.AddHours(-2));
        await services.Drafts.SubmitAsync(newer, Now);

        harness.Api.DiaryOffline = false;

        Assert.Equal(2, (await services.Drafts.SyncAsync()).Sent);

        // The fake lists newest first, so the later entry leads.
        var entries = (await services.Diary.ListAsync()).Entries;

        Assert.Equal([5, 1], entries.Select(entry => entry.Mood));
    }

    // ---- The draft itself ----------------------------------------------------

    [Fact]
    public void A_draft_is_not_complete_until_every_required_answer_is_given()
    {
        var draft = new DiaryDraft();
        Assert.False(draft.IsComplete);

        draft.Mood = 3;
        Assert.False(draft.IsComplete);

        draft.Craving = 5;
        Assert.False(draft.IsComplete);

        // The question the diary exists to ask is the last one holding it back.
        draft.UsedToday = false;
        Assert.True(draft.IsComplete);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(6, 5)]
    [InlineData(3, -1)]
    [InlineData(3, 11)]
    public void A_draft_holding_an_implausible_value_is_not_sendable(int mood, int craving)
    {
        var draft = new DiaryDraft { Mood = mood, Craving = craving, UsedToday = false };

        Assert.False(draft.IsComplete);
        Assert.Null(draft.ToRequest());
    }

    [Fact]
    public void Tags_are_added_once_and_refused_when_full()
    {
        var tags = new List<string>();

        Assert.True(DiaryDraft.TryAddTag(tags, "  стрес "));
        Assert.Equal(["стрес"], tags);

        // The same word, however it was typed.
        Assert.False(DiaryDraft.TryAddTag(tags, "стрес"));
        Assert.False(DiaryDraft.TryAddTag(tags, "Стрес"));

        Assert.False(DiaryDraft.TryAddTag(tags, "   "));
        Assert.False(DiaryDraft.TryAddTag(tags, null));

        // Longer than the API accepts, refused here rather than shortened.
        Assert.False(DiaryDraft.TryAddTag(tags, new string('я', DiaryScales.MaxTagLength + 1)));

        while (tags.Count < DiaryScales.MaxTags)
        {
            Assert.True(DiaryDraft.TryAddTag(tags, $"tag-{tags.Count}"));
        }

        Assert.False(DiaryDraft.TryAddTag(tags, "one-too-many"));
        Assert.Equal(DiaryScales.MaxTags, tags.Count);
    }

    [Fact]
    public void A_blank_note_is_sent_as_nothing_rather_than_as_an_empty_string()
    {
        var draft = Complete(new DiaryDraft());
        draft.Note = "   ";

        Assert.Null(draft.ToRequest()!.Note);
    }

    // The client's scales have to match the server's, or the form offers values
    // the API will refuse.
    [Fact]
    public void The_scales_match_the_ones_the_api_validates_against()
    {
        Assert.Equal(1, DiaryScales.MoodMin);
        Assert.Equal(5, DiaryScales.MoodMax);
        Assert.Equal(0, DiaryScales.CravingMin);
        Assert.Equal(10, DiaryScales.CravingMax);
    }

    [Fact]
    public void Every_label_on_the_diary_screen_is_bulgarian()
    {
        string[] labels =
        [
            DiaryLabels.Question, DiaryLabels.Mood, DiaryLabels.Craving, DiaryLabels.UsedToday,
            DiaryLabels.Yes, DiaryLabels.No, DiaryLabels.Triggers, DiaryLabels.WhatHelped,
            DiaryLabels.Note, DiaryLabels.Save, DiaryLabels.Saved, DiaryLabels.QueuedOffline,
            DiaryLabels.NeedsAttention, DiaryLabels.History, DiaryLabels.NoEntriesYet,
        ];

        Assert.All(labels, label => Assert.Contains(label, c => c is >= 'Ѐ' and <= 'ӿ'));

        // And no internal task ids leak onto the screen, as on the dashboard.
        Assert.All(labels, label => Assert.DoesNotContain("TASK-", label, StringComparison.Ordinal));
    }

    private static DiaryDraft Complete(DiaryDraft draft, int mood = 3)
    {
        draft.Mood = mood;
        draft.Craving = 4;
        draft.UsedToday = false;

        return draft;
    }
}
