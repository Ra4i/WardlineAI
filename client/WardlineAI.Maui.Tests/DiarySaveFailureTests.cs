using System.Net;

namespace WardlineAI.Maui.Tests;

// What a failed diary save is reported as.
//
// These exist because of a real bug: tapping Save showed "запазено на телефона.
// Ще се изпрати щом има връзка" for every failure, including ones where the
// server had answered perfectly well and refused the entry. The catch in
// DiaryDraftSync treated a 401, a 500 and an unreadable response exactly like a
// missing signal, so a diary that was never stored looked to the user like a
// diary safely waiting on the phone.
//
// The rule these pin down: `Waiting` — and so the offline message — means the
// server was never reached, and nothing else. Every other failure is
// `NeedsAttention`, which the screen shows as a real error.
public class DiarySaveFailureTests
{
    // ---- The bug ------------------------------------------------------------

    // A token the server will not take. The phone has a perfectly good
    // connection; the entry is simply not being stored, and saying otherwise
    // hides that completely.
    [Fact]
    public async Task An_unauthorized_save_is_a_real_error_not_offline()
    {
        var result = await SaveFailingWith(HttpStatusCode.Unauthorized);

        Assert.Equal(0, result.Sent);
        Assert.Equal(0, result.Waiting);
        Assert.Equal(1, result.NeedsAttention);
    }

    // A broken server is not a missing signal either. This is the case the old
    // comment named out loud — "No signal, a timeout, a 500" — and got wrong.
    [Fact]
    public async Task A_server_error_is_a_real_error_not_offline()
    {
        var result = await SaveFailingWith(HttpStatusCode.InternalServerError);

        Assert.Equal(0, result.Sent);
        Assert.Equal(0, result.Waiting);
        Assert.Equal(1, result.NeedsAttention);
    }

    // Every non-2xx, whatever it is. The old code special-cased 400 alone and
    // let the rest fall through to the offline path.
    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task No_answered_request_is_ever_reported_as_offline(HttpStatusCode status)
    {
        Assert.Equal(0, (await SaveFailingWith(status)).Waiting);
    }

    // A single 401 is not a failure at all: SessionAuthenticationHandler throws
    // the token away and retries once with a fresh session, and the entry lands.
    // Worth pinning, because it is the reason the tests above have to model a
    // server that keeps refusing rather than one that refuses once.
    [Fact]
    public async Task A_one_off_unauthorized_is_recovered_by_the_session_retry()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        harness.Api.RevokeAll();

        var result = await services.Drafts.SubmitAsync(Draft(), DateTimeOffset.UtcNow);

        Assert.Equal(1, result.Sent);
        Assert.Equal(0, result.Waiting);
        Assert.Equal(0, result.NeedsAttention);
    }

    // ---- The genuine offline case, which must keep working -----------------

    // The one failure the Bulgarian offline message is for. Nothing reached the
    // server, the draft stays on the phone, and the next sync sends it.
    [Fact]
    public async Task A_genuine_connection_failure_is_still_reported_as_offline()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        harness.Api.DiaryOffline = true;

        var result = await services.Drafts.SubmitAsync(Draft(), DateTimeOffset.UtcNow);

        Assert.Equal(0, result.Sent);
        Assert.Equal(1, result.Waiting);
        Assert.Equal(0, result.NeedsAttention);
    }

    // And it recovers: the draft was kept, so reconnecting sends it.
    [Fact]
    public async Task An_entry_held_offline_is_sent_once_the_server_is_reachable()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        harness.Api.DiaryOffline = true;
        await services.Drafts.SubmitAsync(Draft(), DateTimeOffset.UtcNow);

        harness.Api.DiaryOffline = false;

        Assert.Equal(1, (await services.Drafts.SyncAsync()).Sent);
    }

    // ---- The draft survives either way --------------------------------------

    // The rule that outranks everything else here: a draft is deleted only when
    // the server has confirmed it stored the entry. A refusal must not throw
    // away the evening someone described.
    [Fact]
    public async Task A_refused_entry_is_kept_on_the_phone()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        harness.Api.DiaryEntryStatus = HttpStatusCode.InternalServerError;

        await services.Drafts.SubmitAsync(Draft(), DateTimeOffset.UtcNow);

        Assert.NotEmpty(await services.Drafts.PendingAsync());

        // And it is retryable: the next attempt against a working server lands.
        harness.Api.DiaryEntryStatus = null;

        Assert.Equal(1, (await services.Drafts.SyncAsync()).Sent);
    }

    // The status is carried on the exception, so "it will not save" can be
    // answered with which failure it actually was.
    [Fact]
    public async Task The_refusal_carries_the_status_the_server_returned()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        harness.Api.DiaryEntryStatus = HttpStatusCode.ServiceUnavailable;

        var refused = await Assert.ThrowsAsync<DiaryRefusedException>(
            () => services.Diary.CreateAsync(Request()));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);
    }

    // A transport failure surfaces as its own type, so the offline path cannot
    // be reached by anything else.
    [Fact]
    public async Task A_transport_failure_surfaces_as_unreachable()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        harness.Api.DiaryOffline = true;

        await Assert.ThrowsAsync<DiaryUnreachableException>(
            () => services.Diary.CreateAsync(Request()));
    }

    // ---- Helpers ------------------------------------------------------------

    private static async Task<DiaryDraftSync.Result> SaveFailingWith(HttpStatusCode status)
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        harness.Api.DiaryEntryStatus = status;

        return await services.Drafts.SubmitAsync(Draft(), DateTimeOffset.UtcNow);
    }

    private static DiaryDraft Draft() => new()
    {
        Mood = 3,
        Craving = 4,
        UsedToday = false,
    };

    private static CreateDiaryEntry Request() =>
        new(3, 4, false, [], [], null, Guid.NewGuid().ToString());
}
