namespace WardlineAI.Api.Entities.PeerChat;

// One message in the single room for parents. The body is encrypted like every
// other message the app stores. UserId is kept so a person's own messages can
// be marked as theirs and removed with their account; it is never put in a
// response -- people see only Pseudonym.
public class PeerMessage
{
    // A sequence rather than a GUID: the app polls for "everything after the
    // last id I saw", which needs ids that grow.
    public long Id { get; set; }

    public Guid UserId { get; set; }

    public string Pseudonym { get; set; } = null!;

    public byte[] EncryptedBody { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; }

    // Set when enough distinct people report it (PeerChatOptions.HideAfterReports).
    // A hidden message is kept, for an administrator to look at, and shown to no one else.
    public bool Hidden { get; set; }

    public User User { get; set; } = null!;

    public ICollection<PeerMessageReport> Reports { get; set; } = [];
}
