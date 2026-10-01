namespace WardlineAI.Maui.Services.Diary;

public sealed class DiaryDraftSync(DiaryService diary, IDiaryDraftStore store)
{
    public sealed record Result(int Sent, int Waiting, int NeedsAttention)
    {
        public static Result Nothing { get; } = new(0, 0, 0);

        public bool HasOutstanding => Waiting > 0 || NeedsAttention > 0;
    }

    public async Task<Result> SyncAsync(CancellationToken cancellationToken = default)
    {
        var drafts = (await store.ReadAllAsync()).ToList();

        if (drafts.Count == 0)
        {
            return Result.Nothing;
        }

        var sent = 0;
        var waiting = 0;
        var needsAttention = 0;

        var ready = drafts
            .Where(draft => draft.ReadyToSend && draft.IsComplete)
            .OrderBy(draft => draft.SavedAt)
            .ToList();

        var delivered = new List<DiaryDraft>();

        foreach (var draft in ready)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                waiting += ready.Count - delivered.Count - needsAttention;

                break;
            }

            if (draft.ToRequest() is not { } request)
            {
                needsAttention++;

                continue;
            }

            try
            {
                await diary.CreateAsync(request, cancellationToken);

                delivered.Add(draft);
                sent++;
            }
            catch (DiaryRefusedException refused)
            {
                draft.LastError = refused.Message;
                needsAttention++;
            }
            catch (DiaryUnreachableException)
            {
                waiting++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                draft.LastError = exception.Message;
                needsAttention++;
            }
        }

        if (delivered.Count > 0)
        {
            drafts.RemoveAll(delivered.Contains);

            await store.WriteAllAsync(drafts);
        }
        else if (needsAttention > 0)
        {
            await store.WriteAllAsync(drafts);
        }

        return new Result(sent, waiting, needsAttention);
    }

    public async Task<DiaryDraft> CurrentDraftAsync()
    {
        var drafts = await store.ReadAllAsync();

        return drafts
            .Where(draft => !draft.ReadyToSend)
            .OrderByDescending(draft => draft.SavedAt)
            .FirstOrDefault()
            ?? new DiaryDraft();
    }

    public async Task SaveDraftAsync(DiaryDraft draft, DateTimeOffset now)
    {
        var drafts = (await store.ReadAllAsync()).ToList();

        drafts.RemoveAll(stored => stored.ClientEntryId == draft.ClientEntryId);

        if (!draft.IsEmpty)
        {
            draft.SavedAt = now;
            drafts.Add(draft);
        }

        await store.WriteAllAsync(drafts);
    }

    public async Task<Result> SubmitAsync(DiaryDraft draft, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        draft.ReadyToSend = true;
        draft.LastError = null;

        await SaveDraftAsync(draft, now);

        return await SyncAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DiaryDraft>> PendingAsync() =>
        [.. (await store.ReadAllAsync()).Where(draft => draft.ReadyToSend)];
}
