using System.Runtime.CompilerServices;
using WardlineAI.Api.Entities.Profile;

namespace WardlineAI.Api.Services.Chat;

public sealed class DialogueEngineService(ResponseBankRepository banks, ResponseVariantTracker tracker)
{
    private const int WordsPerChunk = 3;
    private static readonly TimeSpan ChunkDelay = TimeSpan.FromMilliseconds(40);

    public string SelectReply(UserMode? mode, string emotionTag, Guid conversationId)
    {
        var bank = banks.ForMode(mode);

        // An unknown tag (classifier and bank drifting apart) degrades to the
        // neutral bank instead of failing the turn.
        var variants = bank.TryGetValue(emotionTag, out var known) ? known : bank[EmotionTags.Neutral];

        var index = tracker.NextIndex(conversationId, emotionTag, variants.Count);

        return variants[index];
    }

    public static async IAsyncEnumerable<string> StreamAsync(
        string text, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // Replies are canned, so streaming is paced artificially to give the
        // client the same typing feel it would get from a live model.
        var words = text.Split(' ');

        for (var i = 0; i < words.Length; i += WordsPerChunk)
        {
            var chunk = string.Join(' ', words.Skip(i).Take(WordsPerChunk));

            yield return i == 0 ? chunk : " " + chunk;

            await Task.Delay(ChunkDelay, cancellationToken);
        }
    }
}
