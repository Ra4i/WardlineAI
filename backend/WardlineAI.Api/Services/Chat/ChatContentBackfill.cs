using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities.Chat;
using WardlineAI.Api.Services.Encryption;

namespace WardlineAI.Api.Services.Chat;

// Moves chat content written before it was encrypted into the encrypted
// columns, once, at startup — after the migration and before the app serves a
// request, so no turn can read a half-migrated conversation.
//
// Idempotent: it only touches rows whose encrypted column is null and whose
// plaintext is not, and it nulls the plaintext as it goes, so a second run
// finds nothing. Interrupted half way, the next start picks up the rest.
//
// Logs counts only. Never a message, a summary, or any part of one.
public sealed class ChatContentBackfill(
    WardlineDbContext database,
    IEncryptionService encryption,
    TimeProvider clock,
    ILogger<ChatContentBackfill> logger)
{
    // Small enough to keep the transaction short on a phone-sized database,
    // large enough not to make a round trip per message.
    public const int BatchSize = 200;

    public async Task<BackfillResult> RunAsync(CancellationToken cancellationToken = default)
    {
        var messages = await BackfillMessagesAsync(cancellationToken);
        var summaries = await BackfillSummariesAsync(cancellationToken);

        if (messages == 0 && summaries == 0)
        {
            logger.LogInformation("No plaintext chat content to encrypt.");
        }
        else
        {
            logger.LogInformation(
                "Encrypted {Messages} chat message(s) and {Summaries} conversation summary/summaries.",
                messages,
                summaries);
        }

        return new BackfillResult(messages, summaries);
    }

    private async Task<int> BackfillMessagesAsync(CancellationToken cancellationToken)
    {
        var total = 0;

        while (true)
        {
            var batch = await database.Messages
                .Where(m => m.EncryptedContent == null && m.Content != null)
                .OrderBy(m => m.CreatedAt)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);

            if (batch.Count == 0)
            {
                return total;
            }

            foreach (var message in batch)
            {
                // Content cannot be null here: the query filtered on it.
                var content = message.Content!;

                message.EncryptedContent = encryption.Encrypt(content);
                message.Content = null;

                // The flag did not exist before this change, so it is derived
                // from the text while the text is still readable. Without this
                // the pointer cooldown would read false for every old reply.
                if (message.Role == MessageRoles.Assistant)
                {
                    message.ContainsCrisisPointer = CrisisSafety.ContainsPointer(content);
                }
            }

            await database.SaveChangesAsync(cancellationToken);

            total += batch.Count;

            // Keeps the change set from growing across batches on a large
            // conversation history.
            database.ChangeTracker.Clear();
        }
    }

    private async Task<int> BackfillSummariesAsync(CancellationToken cancellationToken)
    {
        var total = 0;

        while (true)
        {
            var batch = await database.Conversations
                .Where(c => c.EncryptedSummary == null && c.Summary != null)
                .OrderBy(c => c.StartedAt)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);

            if (batch.Count == 0)
            {
                return total;
            }

            var now = clock.GetUtcNow();

            foreach (var conversation in batch)
            {
                conversation.EncryptedSummary = encryption.Encrypt(conversation.Summary!);
                conversation.Summary = null;
                conversation.UpdatedAt = now;
            }

            await database.SaveChangesAsync(cancellationToken);

            total += batch.Count;

            database.ChangeTracker.Clear();
        }
    }
}

public sealed record BackfillResult(int Messages, int Summaries);
