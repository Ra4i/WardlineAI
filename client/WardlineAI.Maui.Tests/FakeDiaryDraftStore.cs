
namespace WardlineAI.Maui.Tests;

public sealed class FakeDiaryDraftStore : IDiaryDraftStore
{
    private string _json = "[]";

    public int Writes { get; private set; }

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
