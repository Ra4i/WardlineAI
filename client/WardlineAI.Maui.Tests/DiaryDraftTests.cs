
namespace WardlineAI.Maui.Tests;

public class DiaryDraftTests
{
    private static DateTimeOffset Now => DateTimeOffset.UtcNow;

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

        var second = harness.Launch();
        var recovered = await second.Drafts.CurrentDraftAsync();

        Assert.Equal(2, recovered.Mood);
        Assert.Equal(8, recovered.Craving);
        Assert.Equal(["стрес"], recovered.Triggers);

        Assert.Equal(draft.ClientEntryId, recovered.ClientEntryId);
    }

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

        Assert.Equal(0, result.Sent);
        Assert.Equal(0, harness.Api.DiaryCreateAttempts);
        Assert.Equal(3, (await services.Drafts.CurrentDraftAsync()).Mood);
    }

    [Fact]
    public async Task An_untouched_draft_is_not_stored()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Drafts.SaveDraftAsync(new DiaryDraft(), Now);

        Assert.Empty(await services.Drafts.PendingAsync());
        Assert.True((await services.Drafts.CurrentDraftAsync()).IsEmpty);
    }

    [Fact]
    public async Task An_entry_written_offline_is_kept_and_sent_on_reconnect()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        harness.Api.DiaryOffline = true;

        var draft = Complete(await services.Drafts.CurrentDraftAsync());
        var offline = await services.Drafts.SubmitAsync(draft, Now);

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

    [Fact]
    public async Task A_retry_after_a_lost_response_does_not_store_a_second_entry()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var draft = Complete(await services.Drafts.CurrentDraftAsync());

        await services.Diary.CreateAsync(draft.ToRequest()!);

        await services.Drafts.SubmitAsync(draft, Now);

        Assert.Equal(2, harness.Api.DiaryCreateAttempts);
        Assert.Single((await services.Diary.ListAsync()).Entries);
        Assert.Empty(await services.Drafts.PendingAsync());
    }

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

        Assert.Equal(1, (await services.Drafts.SyncAsync()).Sent);
        Assert.Empty(await services.Drafts.PendingAsync());
    }

    [Fact]
    public async Task A_store_that_cannot_be_written_does_not_lose_the_entry_in_hand()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        harness.Drafts.FailWrites = true;

        var draft = Complete(await services.Drafts.CurrentDraftAsync());

        await services.Drafts.SaveDraftAsync(draft, Now);
        await services.Diary.CreateAsync(draft.ToRequest()!);

        Assert.Single((await services.Diary.ListAsync()).Entries);
    }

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

        var entries = (await services.Diary.ListAsync()).Entries;

        Assert.Equal([5, 1], entries.Select(entry => entry.Mood));
    }

    [Fact]
    public void A_draft_is_not_complete_until_every_required_answer_is_given()
    {
        var draft = new DiaryDraft();
        Assert.False(draft.IsComplete);

        draft.Mood = 3;
        Assert.False(draft.IsComplete);

        draft.Craving = 5;
        Assert.False(draft.IsComplete);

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

        Assert.False(DiaryDraft.TryAddTag(tags, "стрес"));
        Assert.False(DiaryDraft.TryAddTag(tags, "Стрес"));

        Assert.False(DiaryDraft.TryAddTag(tags, "   "));
        Assert.False(DiaryDraft.TryAddTag(tags, null));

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
            DiaryLabels.ScaleOption, DiaryLabels.Selected,
        ];

        Assert.All(labels, label => Assert.Contains(label, c => c is >= 'Ѐ' and <= 'ӿ'));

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
