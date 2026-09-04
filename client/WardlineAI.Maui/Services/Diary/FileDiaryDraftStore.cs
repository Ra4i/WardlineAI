using System.Text.Json;

namespace WardlineAI.Maui.Services.Diary;

// Drafts on disk, in the app's private data directory.
//
// One JSON file rather than a database. The set is a handful of small objects
// that are always read and written whole, and a SQLite dependency would buy
// nothing a file does not already give — least of all here, where the only
// thing that matters is that a write which is interrupted cannot destroy what
// was already saved.
//
// That last point is why the write goes to a temporary file first. A process
// killed mid-write leaves the previous file intact, so a crash during the save
// that was supposed to protect an entry cannot be the thing that loses it.
public sealed class FileDiaryDraftStore : IDiaryDraftStore
{
    private const string FileName = "diary-drafts.json";

    // Writes are serialised. The form saves on every change, so two saves can
    // overlap; without this they interleave and the file ends up holding half
    // of each.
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
            // An unreadable file is recoverable — the user starts a fresh entry
            // — and must not take the diary screen down on open. The file is
            // left where it is rather than deleted: if it holds something a
            // later version can read, deleting it now is the one irreversible
            // thing this class could do.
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

            // Temp file first, then replace. On every platform this app runs
            // on, the move is atomic within a directory, so the file is either
            // the old set or the new one and never a truncated mixture.
            await File.WriteAllTextAsync(TempPath, json);

            File.Move(TempPath, Path, overwrite: true);
        }
        catch (Exception)
        {
            // A failed save must not take the form down with it — the draft is
            // still in memory and on screen, and the next keystroke tries
            // again. Losing the file is bad; losing the session because saving
            // failed would be worse.
        }
        finally
        {
            _gate.Release();
        }
    }
}
