namespace WardlineAI.Api.Entities.Chat;

public class Message
{
    public Guid Id { get; set; }
    public Guid ConversationId { get; set; }
    public string Role { get; set; } = null!;

    // What was said, encrypted with IEncryptionService, exactly as the diary's
    // note and tags are. Nothing queries inside it: history is ordered by
    // CreatedAt, and the one check that used to read message text now reads
    // ContainsCrisisPointer instead.
    public byte[]? EncryptedContent { get; set; }

    // The pre-encryption column. Writes never set it any more; it is kept
    // nullable so existing rows survive until the backfill has moved them
    // (ChatContentBackfill), and a later migration drops it.
    public string? Content { get; set; }

    // Whether this reply ends with the 112 pointer. Set when the reply is
    // stored, so CrisisSafety's "was it shown recently" check is a predicate
    // on a non-sensitive column rather than a decryption of recent replies:
    // the crisis pointer must keep working even if a message cannot be
    // decrypted at all.
    public bool ContainsCrisisPointer { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string? EmotionTag { get; set; }

    public Conversation Conversation { get; set; } = null!;
}

public static class MessageRoles
{
    public const string User = "user";
    public const string Assistant = "assistant";
}
