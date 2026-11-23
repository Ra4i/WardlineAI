namespace WardlineAI.Api.Entities.Safety;

public class SafeModeLocation
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    // Encrypted at rest (AES-GCM, as the trusted contacts are): the database
    // never holds a readable position. Each holds the invariant-culture text of
    // the number.
    public byte[] EncryptedLatitude { get; set; } = null!;
    public byte[] EncryptedLongitude { get; set; } = null!;
    public DateTimeOffset RecordedAt { get; set; }

    public User User { get; set; } = null!;
}
