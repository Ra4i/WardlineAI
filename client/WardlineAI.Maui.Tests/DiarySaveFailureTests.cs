using System.Net;

namespace WardlineAI.Maui.Tests;

public class DiarySaveFailureTests
{
    [Fact]
    public async Task An_unauthorized_save_is_a_real_error_not_offline()
    {
        var result = await SaveFailingWith(HttpStatusCode.Unauthorized);

        Assert.Equal(0, result.Sent);
        Assert.Equal(0, result.Waiting);
        Assert.Equal(1, result.NeedsAttention);
    }

    [Fact]
    public async Task A_server_error_is_a_real_error_not_offline()
    {
        var result = await SaveFailingWith(HttpStatusCode.InternalServerError);

        Assert.Equal(0, result.Sent);
        Assert.Equal(0, result.Waiting);
        Assert.Equal(1, result.NeedsAttention);
    }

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

    [Fact]
    public async Task A_refused_entry_is_kept_on_the_phone()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        harness.Api.DiaryEntryStatus = HttpStatusCode.InternalServerError;

        await services.Drafts.SubmitAsync(Draft(), DateTimeOffset.UtcNow);

        Assert.NotEmpty(await services.Drafts.PendingAsync());

        harness.Api.DiaryEntryStatus = null;

        Assert.Equal(1, (await services.Drafts.SyncAsync()).Sent);
    }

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
