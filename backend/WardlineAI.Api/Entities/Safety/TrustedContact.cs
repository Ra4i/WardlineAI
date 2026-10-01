namespace WardlineAI.Api.Entities.Safety;

public class TrustedContact
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    public byte[] EncryptedName { get; set; } = null!;

    public byte[] EncryptedPhoneNumber { get; set; } = null!;

    public byte[]? EncryptedEmail { get; set; }

    public string? Relationship { get; set; }
    public int Priority { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public User User { get; set; } = null!;
}
