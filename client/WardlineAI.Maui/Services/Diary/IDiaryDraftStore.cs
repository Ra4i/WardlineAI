namespace WardlineAI.Maui.Services.Diary;

// The seam over local storage. Everything draft-related depends on this rather
// than on FileSystem, so the persistence rules can be exercised without a
// device — the same arrangement ISessionStore has over SecureStorage.
//
// Plain storage, not the keystore. A diary entry is more private than a session
// token, but it is also far bigger and read on every keystroke; SecureStorage is
// for small secrets and would be the wrong tool. The file lives in the app's
// private directory, which is what stops other apps reading it.
public interface IDiaryDraftStore
{
    // Every draft held locally: the one being written, and any that failed to
    // send. Empty when there is nothing outstanding.
    Task<IReadOnlyList<DiaryDraft>> ReadAllAsync();

    // Replaces the stored set. Called on every change to the form, so it has to
    // be cheap and it has to be safe to call constantly.
    Task WriteAllAsync(IReadOnlyList<DiaryDraft> drafts);
}
