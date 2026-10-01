using System.Text.Json;

namespace WardlineAI.Maui.Services.Diary;

public sealed class FileDiaryDraftStore : IDiaryDraftStore
{
    private const string FileName = "diary-drafts.json";

    private readonly SemaphoreSlim _gate = new(1, 1);

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false,
    };

    private static string Path => System.IO.Path.Combine(FileSystem.AppDataDirectory, FileName);

    private static string TempPath => Path + ".tmp";

    public async Task<IReadOnlyList<DiaryDraft>> ReadAllAsync()
    {
        await _gate.WaitAsync();

        try
        {
            if (!File.Exists(Path))
            {
                return [];
            }

            var json = await File.ReadAllTextAsync(Path);

            return JsonSerializer.Deserialize<List<DiaryDraft>>(json, SerializerOptions) ?? [];
        }
        catch (Exception)
        {
            return [];
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task WriteAllAsync(IReadOnlyList<DiaryDraft> drafts)
    {
        await _gate.WaitAsync();

        try
        {
            var json = JsonSerializer.Serialize(drafts, SerializerOptions);

            await File.WriteAllTextAsync(TempPath, json);

            File.Move(TempPath, Path, overwrite: true);
        }
        catch (Exception)
        {
        }
        finally
        {
            _gate.Release();
        }
    }
}
