namespace WardlineAI.Maui.Services.Diary;

// Gets finished drafts to the server, and keeps the ones it cannot.
//
// This is the whole of "syncs when back online". It is a plain method rather
// than a background service on purpose: the diary screen calls it when it
// opens and after every save, and those are the two moments a user is actually
// waiting for their entry to land. A timer would add a second failure mode for
// no benefit the person would notice.
//
// The rule everything here follows: a draft is deleted only when the server has
// confirmed it stored the entry. Not on a timeout, not on a refusal, not on an
// unreadable response. Losing an evening someone described is the one outcome
// this feature must never produce, and every branch below is written with that
// in mind.
//
// The second rule, and the one this class got wrong: `waiting` means the server
// was never reached, and nothing else. Every other failure — any status it
// answered with, anything unexpected — is `needsAttention`. The two drive
// different messages on screen, and reporting a real error as "saved on your
// phone" tells someone their entry is safe when it was never stored.
public sealed class DiaryDraftSync(DiaryService diary, IDiaryDraftStore store)
{
    // What one pass achieved. Returned rather than logged so the screen can say
    // "saved" or "still waiting" from the same call it already makes.
    public sealed record Result(int Sent, int Waiting, int NeedsAttention)
    {
        public static Result Nothing { get; } = new(0, 0, 0);

        // Whether anything is still outstanding, for a screen deciding whether
        // to show the pending indicator.
        public bool HasOutstanding => Waiting > 0 || NeedsAttention > 0;
    }

    // Sends every draft the user has finished, oldest first.
    //
    // Oldest first so a queue that built up offline reaches the server in the
    // order it was written — the diary is a sequence of days, and delivering
    // last night before the night before would file them wrongly.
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

        // A draft still being written is not something to send. It stays on
        // disk — that is what makes it survive the app being killed — but the
        // user has not finished with it.
        var ready = drafts
            .Where(draft => draft.ReadyToSend && draft.IsComplete)
            .OrderBy(draft => draft.SavedAt)
            .ToList();

        var delivered = new List<DiaryDraft>();

        foreach (var draft in ready)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                // Whatever is left stays queued. Cancelling a sync must not
                // look like a failure of the entries it never reached.
                waiting += ready.Count - delivered.Count - needsAttention;

                break;
            }

            if (draft.ToRequest() is not { } request)
            {
                // Complete said yes and ToRequest said no. Unreachable, but a
                // draft that cannot be turned into a request is kept rather
                // than dropped on the strength of an invariant.
                needsAttention++;

                continue;
            }

            try
            {
                await diary.CreateAsync(request, cancellationToken);

                // Only here — after the server has said it has the entry — does
                // the local copy stop being the only copy.
                delivered.Add(draft);
                sent++;
            }
            catch (DiaryRefusedException refused)
            {
                // The server was reached and answered with a non-2xx. It does
                // not matter which one: a 400 for a bad value, a 401 for a token
                // it will not take, a 500 because something broke over there —
                // all of them are real errors that a person has to see. The
                // draft is kept, flagged with the status, and shown on the
                // screen to be dealt with.
                //
                // This must never be counted as waiting. "Saved on your phone
                // until there is a connection" said to someone who HAS a
                // connection is a lie that hides the failure completely, which
                // is exactly how this bug stayed invisible.
                draft.LastError = refused.Message;
                needsAttention++;
            }
            catch (DiaryUnreachableException)
            {
                // The only genuine offline case: nothing reached the server.
                // The entry stays on disk and the next sync sends it, which is
                // safe because the draft carries its client id and the server
                // treats a repeat as the same entry.
                waiting++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Something unforeseen — an unreadable response body, a bug
                // here. Kept as a last resort so one bad draft cannot end the
                // loop for the rest of the queue, but counted as needing
                // attention rather than as waiting: an error nobody predicted is
                // the last thing that should be reported as a missing signal.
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
            // The flags set above are worth keeping even though nothing was
            // removed, so the screen can explain itself after a restart.
            await store.WriteAllAsync(drafts);
        }

        return new Result(sent, waiting, needsAttention);
    }

    // The draft the form is currently editing: the newest unsent one, or a new
    // one if there is nothing outstanding.
    //
    // "Unsent" and not "today's" deliberately. A draft written last night that
    // never reached the server is the thing the user was in the middle of, and
    // opening the diary should put them back in it rather than start a blank
    // page over the top of an entry they think they have already written.
    public async Task<DiaryDraft> CurrentDraftAsync()
    {
        var drafts = await store.ReadAllAsync();

        return drafts
            .Where(draft => !draft.ReadyToSend)
            .OrderByDescending(draft => draft.SavedAt)
            .FirstOrDefault()
            ?? new DiaryDraft();
    }

    // Writes the draft back, replacing any earlier version of itself.
    //
    // Called on every change to the form. An untouched draft is not stored:
    // opening the diary and closing it again should leave nothing behind.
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

    // Marks the draft finished and tries to send it, in that order.
    //
    // The order is the point: the draft is on disk as ready before the request
    // is made, so an app killed during the send finds it queued on next launch
    // rather than losing it. A send that succeeds removes it; one that does not
    // leaves it exactly where SyncAsync will find it.
    public async Task<Result> SubmitAsync(DiaryDraft draft, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        draft.ReadyToSend = true;
        draft.LastError = null;

        await SaveDraftAsync(draft, now);

        return await SyncAsync(cancellationToken);
    }

    // Everything still outstanding, for the screen's pending indicator.
    public async Task<IReadOnlyList<DiaryDraft>> PendingAsync() =>
        [.. (await store.ReadAllAsync()).Where(draft => draft.ReadyToSend)];
}
