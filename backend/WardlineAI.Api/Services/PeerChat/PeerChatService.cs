using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Contracts.PeerChat;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities.PeerChat;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Services.PeerChat;

// The parents' room. Nothing here calls the AI service: the crisis classifier
// is not run on these messages and the room is not described as monitored.
public sealed class PeerChatService(
    WardlineDbContext database,
    IEncryptionService encryption,
    PeerPseudonyms pseudonyms,
    PeerChatRateLimiter rateLimiter,
    IOptions<PeerChatOptions> options,
    TimeProvider clock,
    ILogger<PeerChatService> logger)
{
    private readonly PeerChatOptions _options = options.Value;

    // The access rule, enforced here and not in the app: only someone whose
    // stored mode is parent. Read from the row on every call, so a person who
    // switches mode loses access on their next request.
    public async Task RequireParentAsync(Guid userId, CancellationToken cancellationToken)
    {
        var mode = await database.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.Mode)
            .SingleOrDefaultAsync(cancellationToken);

        if (mode != UserMode.Parent)
        {
            throw new ForbiddenException("The parents' chat is only open in parent mode.");
        }
    }

    // The last PageSize visible messages, oldest first; with after, only those
    // newer than that id.
    public async Task<IReadOnlyList<PeerMessageResponse>> ListAsync(
        Guid userId, long? after, CancellationToken cancellationToken)
    {
        var query = database.PeerMessages.AsNoTracking().Where(message => !message.Hidden);

        if (after is { } afterId)
        {
            query = query.Where(message => message.Id > afterId);
        }

        var rows = await query
            .OrderByDescending(message => message.Id)
            .Take(_options.PageSize)
            .ToListAsync(cancellationToken);

        rows.Reverse();

        var messages = new List<PeerMessageResponse>(rows.Count);

        foreach (var row in rows)
        {
            if (TryDecrypt(row) is not { } text)
            {
                continue;
            }

            messages.Add(new PeerMessageResponse(
                row.Id, row.Pseudonym, text, row.CreatedAt, row.UserId == userId));
        }

        return messages;
    }

    public async Task<PeerMessageResponse> PostAsync(
        Guid userId, string? text, CancellationToken cancellationToken)
    {
        var problem = PeerMessagePolicy.Check(text, _options.MaxMessageLength, out var body);

        if (problem != PeerMessageProblem.None)
        {
            throw new ValidationException(PeerMessagePolicy.Explain(problem, _options.MaxMessageLength));
        }

        // After the content check, so a refused message does not spend the
        // person's allowance.
        if (!rateLimiter.TryAcquire(userId))
        {
            throw new TooManyRequestsException(
                "Изпращаш твърде бързо. Изчакай малко и опитай отново.");
        }

        var message = new PeerMessage
        {
            UserId = userId,
            Pseudonym = pseudonyms.For(userId),
            EncryptedBody = encryption.Encrypt(body),
            CreatedAt = clock.GetUtcNow(),
        };

        database.PeerMessages.Add(message);
        await database.SaveChangesAsync(cancellationToken);

        return new PeerMessageResponse(message.Id, message.Pseudonym, body, message.CreatedAt, Mine: true);
    }

    // One report per person per message; a second is accepted and counts for
    // nothing, so a double tap is not an error. Enough distinct reports hide
    // the message.
    public async Task ReportAsync(Guid userId, long messageId, CancellationToken cancellationToken)
    {
        var author = await database.PeerMessages
            .AsNoTracking()
            .Where(message => message.Id == messageId && !message.Hidden)
            .Select(message => (Guid?)message.UserId)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("That message was not found.");

        if (author == userId)
        {
            throw new ValidationException("Не можеш да докладваш собственото си съобщение.");
        }

        var already = await database.PeerMessageReports
            .AnyAsync(report => report.MessageId == messageId && report.ReporterId == userId, cancellationToken);

        if (!already)
        {
            database.PeerMessageReports.Add(new PeerMessageReport
            {
                MessageId = messageId,
                ReporterId = userId,
                CreatedAt = clock.GetUtcNow(),
            });

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // The same person reported it twice at once; the first one stands.
                return;
            }
        }

        // One statement, so that two reports landing together cannot each see
        // one fewer than there are: whichever commits last counts both.
        var threshold = _options.HideAfterReports;

        var hidden = await database.PeerMessages
            .Where(message => message.Id == messageId && !message.Hidden
                && message.Reports.Count >= threshold)
            .ExecuteUpdateAsync(set => set.SetProperty(message => message.Hidden, true), cancellationToken);

        if (hidden > 0)
        {
            logger.LogInformation("Peer chat message {MessageId} was hidden after {Reports} reports.", messageId, threshold);
        }
    }

    // --- administrators --------------------------------------------------------

    public async Task<IReadOnlyList<AdminPeerMessageResponse>> ListReportedAsync(
        CancellationToken cancellationToken)
    {
        var rows = await database.PeerMessages
            .AsNoTracking()
            .Where(message => message.Reports.Count > 0)
            .Select(message => new { Message = message, ReportCount = message.Reports.Count })
            .OrderByDescending(row => row.ReportCount)
            .ThenByDescending(row => row.Message.Id)
            .Take(200)
            .ToListAsync(cancellationToken);

        var result = new List<AdminPeerMessageResponse>(rows.Count);

        foreach (var row in rows)
        {
            result.Add(new AdminPeerMessageResponse(
                row.Message.Id,
                row.Message.Pseudonym,
                TryDecrypt(row.Message) ?? string.Empty,
                row.Message.CreatedAt,
                row.ReportCount,
                row.Message.Hidden));
        }

        return result;
    }

    public async Task DeleteAsync(long messageId, CancellationToken cancellationToken)
    {
        // The reports go with it (ON DELETE CASCADE).
        var deleted = await database.PeerMessages
            .Where(message => message.Id == messageId)
            .ExecuteDeleteAsync(cancellationToken);

        if (deleted == 0)
        {
            throw new NotFoundException("That message was not found.");
        }
    }

    // --- housekeeping ----------------------------------------------------------

    // Deletes everything older than the retention window, and the reports with
    // it. Returns how many messages went.
    public async Task<int> PruneAsync(CancellationToken cancellationToken)
    {
        var cutoff = clock.GetUtcNow().AddDays(-_options.RetentionDays);

        return await database.PeerMessages
            .Where(message => message.CreatedAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken);
    }

    // A person who deletes their account takes their messages with them.
    public async Task<int> DeleteAllOfAsync(Guid userId, CancellationToken cancellationToken) =>
        await database.PeerMessages
            .Where(message => message.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);

    private string? TryDecrypt(PeerMessage message)
    {
        try
        {
            return encryption.Decrypt(message.EncryptedBody);
        }
        catch (DecryptionException exception)
        {
            // One unreadable row (an old key) must not take the room down.
            logger.LogError(exception, "A peer chat message could not be decrypted and was left out.");

            return null;
        }
    }
}
