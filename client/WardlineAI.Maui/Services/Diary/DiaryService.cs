using System.Net;
using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.Diary;

public sealed class DiaryService(WardlineApiClient api)
{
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

    public async Task<DiaryEntry> UpdateAsync(
        string entryId, UpdateDiaryEntry update, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            () => api.Http.PatchAsJsonAsync($"/diary-entries/{entryId}", update, cancellationToken),
            cancellationToken);

        await ThrowIfRefusedAsync(response, cancellationToken);

        return await ReadAsync(response, cancellationToken);
    }

    private static async Task<HttpResponseMessage> SendAsync(
        Func<Task<HttpResponseMessage>> send, CancellationToken cancellationToken)
    {
        try
        {
            return await send();
        }
        catch (HttpRequestException exception)
        {
            throw new DiaryUnreachableException(exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DiaryUnreachableException(exception);
        }
    }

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

public sealed class DiaryRefusedException(HttpStatusCode statusCode, string body)
    : Exception($"The diary entry was refused with {(int)statusCode} {statusCode}.")
{
    public HttpStatusCode StatusCode { get; } = statusCode;

    public string Body { get; } = body;
}

public sealed class DiaryUnreachableException(Exception cause)
    : Exception("The API could not be reached.", cause);
