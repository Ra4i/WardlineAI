using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Tests;

// The draft store, in memory. Stands in for FileDiaryDraftStore, which needs a
// device for FileSystem.AppDataDirectory.
//
// It round-trips through JSON rather than handing back the same objects, so a
// test that "restarts the app" gets what a real reload would give it — separate
// instances, and only the fields that actually serialise.
public sealed class FakeDiaryDraftStore : IDiaryDraftStore
{
    private string _json = "[]";

    public int Writes { get; private set; }

    // Simulates a store that cannot be written to — a full disk, a revoked
    // permission. The draft must survive in memory regardless.
    public bool FailWrites { get; set; }

    public Task<IReadOnlyList<DiaryDraft>> ReadAllAsync() =>
        Task.FromResult<IReadOnlyList<DiaryDraft>>(
            System.Text.Json.JsonSerializer.Deserialize<List<DiaryDraft>>(_json) ?? []);

    public Task WriteAllAsync(IReadOnlyList<DiaryDraft> drafts)
    {
        Writes++;

        if (!FailWrites)
        {
            _json = System.Text.Json.JsonSerializer.Serialize(drafts);
        }

        return Task.CompletedTask;
    }
}
