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
        using var response = await api.Http.PostAsJsonAsync("/diary-entries", entry, cancellationToken);

        await ThrowIfRefusedAsync(response, cancellationToken);

        response.EnsureSuccessStatusCode();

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
        using var response = await api.Http.PatchAsJsonAsync(
            $"/diary-entries/{entryId}", update, cancellationToken);

        await ThrowIfRefusedAsync(response, cancellationToken);

        response.EnsureSuccessStatusCode();

        return await ReadAsync(response, cancellationToken);
    }

    // A 400 is the server saying the entry itself is wrong, which no amount of
    // retrying will fix. Separated from every other failure so the sync pass can
    // tell "try again in a minute" from "this needs a person" — see
    // DiaryDraftSync.
    private static async Task ThrowIfRefusedAsync(
        HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode != HttpStatusCode.BadRequest)
        {
            return;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        throw new DiaryRefusedException(body);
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

// The server understood the request and refused it: an implausible value, a tag
// too long, an edit to a day that has closed.
//
// Its own type because it is the one failure a retry cannot resolve, and the
// difference decides whether a draft stays in the queue or waits for a person.
public sealed class DiaryRefusedException(string body)
    : Exception("The diary entry was refused.")
{
    // The raw response, kept for logging. Not shown to the user — the screen
    // has its own Bulgarian wording, and an API error body is not it.
    public string Body { get; } = body;
}
