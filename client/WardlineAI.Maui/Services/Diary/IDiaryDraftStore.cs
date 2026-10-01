namespace WardlineAI.Maui.Services.Diary;

public interface IDiaryDraftStore
{
    Task<IReadOnlyList<DiaryDraft>> ReadAllAsync();

    Task WriteAllAsync(IReadOnlyList<DiaryDraft> drafts);
}
