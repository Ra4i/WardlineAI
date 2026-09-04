namespace WardlineAI.Api.Entities.Safety;

public class TrustedContact
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    // Encrypted at the application layer; stored as bytea.
    public byte[] EncryptedName { get; set; } = null!;

    // Encrypted at the application layer; stored as bytea.
    public byte[] EncryptedPhoneNumber { get; set; } = null!;

    // Encrypted at the application layer; stored as bytea.
    public byte[]? EncryptedEmail { get; set; }

    public string? Relationship { get; set; }
    public int Priority { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public User User { get; set; } = null!;
}
