using System.Net;
using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Diary;

// The diary's four calls. Same arrangement as the other services: requests go
// through WardlineApiClient, so the session token is attached by the pipeline
// and nothing here touches it.
public sealed class DiaryService(WardlineApiClient api)
{
    // Stores an entry, or returns the one already stored under the same client
    // id. Both are success — see DiaryEntriesController on why a retry answers
    // 200 rather than 201.
    public async Task<DiaryEntry> CreateAsync(
        CreateDiaryEntry entry, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            () => api.Http.PostAsJsonAsync("/diary-entries", entry, cancellationToken),
            cancellationToken);

        await ThrowIfRefusedAsync(response, cancellationToken);

        return await ReadAsync(response, cancellationToken);
    }

    public async Task<DiaryEntryPage> ListAsync(
        string? cursor = null, CancellationToken cancellationToken = default)
    {
        var url = string.IsNullOrWhiteSpace(cursor)
            ? "/diary-entries"
            : $"/diary-entries?cursor={Uri.EscapeDataString(cursor)}";

        return await api.Http.GetFromJsonAsync<DiaryEntryPage>(url, cancellationToken)
            ?? throw new InvalidOperationException("The API returned no diary entries.");
    }

    // One entry, or null if it is not the caller's or no longer exists.
    public async Task<DiaryEntry?> GetAsync(
        string entryId, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.GetAsync($"/diary-entries/{entryId}", cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        return await ReadAsync(response, cancellationToken);
    }

    // Corrects today's entry. The API refuses an edit to a past day with a 400,
    // which surfaces here as DiaryRefusedException carrying the reason.
    public async Task<DiaryEntry> UpdateAsync(
        string entryId, UpdateDiaryEntry update, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            () => api.Http.PatchAsJsonAsync($"/diary-entries/{entryId}", update, cancellationToken),
            cancellationToken);

        // Covers every non-2xx now, so no EnsureSuccessStatusCode behind it.
        await ThrowIfRefusedAsync(response, cancellationToken);

        return await ReadAsync(response, cancellationToken);
    }

    // Makes the request, and turns a failure to reach the server at all into
    // DiaryUnreachableException.
    //
    // The send and the response are separated on purpose, and this is the seam.
    // Only a failure to reach the server is a connectivity problem; once it has
    // answered, whatever it said is an answer and travels as
    // DiaryRefusedException instead. Collapsing the two is what let a 401 look
    // like a missing signal.
    private static async Task<HttpResponseMessage> SendAsync(
        Func<Task<HttpResponseMessage>> send, CancellationToken cancellationToken)
    {
        try
        {
            return await send();
        }
        catch (HttpRequestException exception)
        {
            // No route to the host, connection refused, DNS failure, TLS
            // failure. Nothing reached the server.
            throw new DiaryUnreachableException(exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The client's own timeout, not the caller giving up. On a phone
            // that is a bad connection, so it counts as unreachable — and it is
            // caught here rather than escaping, which is what used to leave the
            // screen with no message at all.
            throw new DiaryUnreachableException(exception);
        }
    }

    // Any non-2xx answer. The server was reached and said no, and that is a real
    // error however it is spelled — a 400 for a bad value, a 401 for a token it
    // will not take, a 500 because something broke over there.
    //
    // This used to check only for 400, which meant every other status fell
    // through EnsureSuccessStatusCode as a bare HttpRequestException and was
    // caught by DiaryDraftSync's catch-all as "no connection". A signed-out user
    // and a broken server both showed "saved on your phone", and the entry never
    // arrived. Reaching the server is the only thing that counts as being
    // online; what it then says is a separate question.
    private static async Task ThrowIfRefusedAsync(
        HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        throw new DiaryRefusedException(response.StatusCode, body);
    }

    private static async Task<DiaryEntry> ReadAsync(
        HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var entry = await response.Content.ReadFromJsonAsync<DiaryEntry>(cancellationToken);

        return entry?.EntryId is { Length: > 0 }
            ? entry
            : throw new InvalidOperationException("The API did not return a diary entry.");
    }
}

// The server was reached and answered with a non-2xx: an implausible value, a
// tag too long, an edit to a day that has closed, a token it will not take, or
// something broken on its own side.
//
// Its own type because the thing that matters is that the server ANSWERED. A
// draft in this state is not waiting for a signal — it is waiting for a person —
// and it must never be reported as "saved on your phone until there is a
// connection", because there is a connection.
public sealed class DiaryRefusedException(HttpStatusCode statusCode, string body)
    : Exception($"The diary entry was refused with {(int)statusCode} {statusCode}.")
{
    // The status the server actually returned. Carried so a failure can be told
    // apart in a log or a bug report — "it does not save" is very much easier to
    // act on when it says 401 rather than 500.
    public HttpStatusCode StatusCode { get; } = statusCode;

    // The raw response, kept for logging. Not shown to the user — the screen
    // has its own Bulgarian wording, and an API error body is not it.
    public string Body { get; } = body;
}

// Nothing reached the server: no network, host unreachable, connection refused,
// DNS or TLS failure, or the request timed out.
//
// This is the ONLY failure that means "offline", and so the only one that may
// produce the "запазено на телефона" message. It is a distinct type rather than
// a status check precisely so that the offline path cannot be reached by
// accident — anything the server said travels as DiaryRefusedException instead.
public sealed class DiaryUnreachableException(Exception cause)
    : Exception("The API could not be reached.", cause);
