namespace WardlineAI.Maui.Services.Safety;

// Mirrors the API's decrypted TrustedContactResponse. The client never sees,
// stores or logs the encrypted bytes — decryption happens once, server side,
// on the way into this response.
public sealed class TrustedContact : IEquatable<TrustedContact>
{
    public string Id { get; init; }
    public string Name { get; init; }
    public string PhoneNumber { get; init; }
    public string? Email { get; init; }
    public string? Relationship { get; init; }
    public int Priority { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }

    public TrustedContact(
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

    public bool Equals(TrustedContact? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Id, other.Id)
        && EqualityComparer<string>.Default.Equals(Name, other.Name)
        && EqualityComparer<string>.Default.Equals(PhoneNumber, other.PhoneNumber)
        && EqualityComparer<string?>.Default.Equals(Email, other.Email)
        && EqualityComparer<string?>.Default.Equals(Relationship, other.Relationship)
        && EqualityComparer<int>.Default.Equals(Priority, other.Priority)
        && EqualityComparer<DateTimeOffset>.Default.Equals(CreatedAt, other.CreatedAt)
        && EqualityComparer<DateTimeOffset>.Default.Equals(UpdatedAt, other.UpdatedAt);

    public override bool Equals(object? obj) => Equals(obj as TrustedContact);

    public override int GetHashCode() => HashCode.Combine(Id, Name, PhoneNumber, Email, Relationship, Priority, CreatedAt, UpdatedAt);

    public override string ToString() =>
        $"TrustedContact {{ Id = {Id}, Name = {Name}, PhoneNumber = {PhoneNumber}, Email = {Email}, Relationship = {Relationship}, Priority = {Priority}, CreatedAt = {CreatedAt}, UpdatedAt = {UpdatedAt} }}";

    public static bool operator ==(TrustedContact? left, TrustedContact? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(TrustedContact? left, TrustedContact? right) => !(left == right);
}

// What the create and update calls send. The same shape serves both, exactly
// as CreateTrustedContactRequest and UpdateTrustedContactRequest do on the
// API: for an update, a null field means "leave alone", and an empty string
// for Email is the one documented way to clear it.
public sealed class TrustedContactInput : IEquatable<TrustedContactInput>
{
    public string? Name { get; init; }
    public string? PhoneNumber { get; init; }
    public string? Email { get; init; }
    public string? Relationship { get; init; }
    public int? Priority { get; init; }

    public TrustedContactInput(string? name, string? phoneNumber, string? email, string? relationship, int? priority)
    {
        Name = name;
        PhoneNumber = phoneNumber;
        Email = email;
        Relationship = relationship;
        Priority = priority;
    }

    public bool Equals(TrustedContactInput? other) =>
        other is not null
        && EqualityComparer<string?>.Default.Equals(Name, other.Name)
        && EqualityComparer<string?>.Default.Equals(PhoneNumber, other.PhoneNumber)
        && EqualityComparer<string?>.Default.Equals(Email, other.Email)
        && EqualityComparer<string?>.Default.Equals(Relationship, other.Relationship)
        && EqualityComparer<int?>.Default.Equals(Priority, other.Priority);

    public override bool Equals(object? obj) => Equals(obj as TrustedContactInput);

    public override int GetHashCode() => HashCode.Combine(Name, PhoneNumber, Email, Relationship, Priority);

    public override string ToString() =>
        $"TrustedContactInput {{ Name = {Name}, PhoneNumber = {PhoneNumber}, Email = {Email}, Relationship = {Relationship}, Priority = {Priority} }}";

    public static bool operator ==(TrustedContactInput? left, TrustedContactInput? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(TrustedContactInput? left, TrustedContactInput? right) => !(left == right);
}
