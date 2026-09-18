namespace WardlineAI.Api.Contracts.Safety;

// Decrypted for the caller who owns the row. Name, phone and email never
// appear anywhere else on the wire in plaintext — see TrustedContactsController.
public sealed class TrustedContactResponse : IEquatable<TrustedContactResponse>
{
    public string Id { get; init; }
    public string Name { get; init; }
    public string PhoneNumber { get; init; }
    public string? Email { get; init; }
    public string? Relationship { get; init; }
    public int Priority { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }

    public TrustedContactResponse(
        string id,
        string name,
        string phoneNumber,
        string? email,
        string? relationship,
        int priority,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt)
    {
        Id = id;
        Name = name;
        PhoneNumber = phoneNumber;
        Email = email;
        Relationship = relationship;
        Priority = priority;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
    }

    public bool Equals(TrustedContactResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Id, other.Id)
        && EqualityComparer<string>.Default.Equals(Name, other.Name)
        && EqualityComparer<string>.Default.Equals(PhoneNumber, other.PhoneNumber)
        && EqualityComparer<string?>.Default.Equals(Email, other.Email)
        && EqualityComparer<string?>.Default.Equals(Relationship, other.Relationship)
        && EqualityComparer<int>.Default.Equals(Priority, other.Priority)
        && EqualityComparer<DateTimeOffset>.Default.Equals(CreatedAt, other.CreatedAt)
        && EqualityComparer<DateTimeOffset>.Default.Equals(UpdatedAt, other.UpdatedAt);

    public override bool Equals(object? obj) => Equals(obj as TrustedContactResponse);

    public override int GetHashCode() => HashCode.Combine(Id, Name, PhoneNumber, Email, Relationship, Priority, CreatedAt, UpdatedAt);

    public override string ToString() =>
        $"TrustedContactResponse {{ Id = {Id}, Name = {Name}, PhoneNumber = {PhoneNumber}, Email = {Email}, "
        + $"Relationship = {Relationship}, Priority = {Priority}, CreatedAt = {CreatedAt}, UpdatedAt = {UpdatedAt} }}";

    public static bool operator ==(TrustedContactResponse? left, TrustedContactResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(TrustedContactResponse? left, TrustedContactResponse? right) => !(left == right);
}
