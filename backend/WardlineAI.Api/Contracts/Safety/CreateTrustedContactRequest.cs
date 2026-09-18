namespace WardlineAI.Api.Contracts.Safety;

public sealed class CreateTrustedContactRequest : IEquatable<CreateTrustedContactRequest>
{
    public string? Name { get; init; }
    public string? PhoneNumber { get; init; }
    public string? Email { get; init; }
    public string? Relationship { get; init; }
    public int? Priority { get; init; }

    public CreateTrustedContactRequest(string? name, string? phoneNumber, string? email, string? relationship, int? priority)
    {
        Name = name;
        PhoneNumber = phoneNumber;
        Email = email;
        Relationship = relationship;
        Priority = priority;
    }

    public bool Equals(CreateTrustedContactRequest? other) =>
        other is not null
        && EqualityComparer<string?>.Default.Equals(Name, other.Name)
        && EqualityComparer<string?>.Default.Equals(PhoneNumber, other.PhoneNumber)
        && EqualityComparer<string?>.Default.Equals(Email, other.Email)
        && EqualityComparer<string?>.Default.Equals(Relationship, other.Relationship)
        && EqualityComparer<int?>.Default.Equals(Priority, other.Priority);

    public override bool Equals(object? obj) => Equals(obj as CreateTrustedContactRequest);

    public override int GetHashCode() => HashCode.Combine(Name, PhoneNumber, Email, Relationship, Priority);

    public override string ToString() =>
        $"CreateTrustedContactRequest {{ Name = {Name}, PhoneNumber = {PhoneNumber}, Email = {Email}, "
        + $"Relationship = {Relationship}, Priority = {Priority} }}";

    public static bool operator ==(CreateTrustedContactRequest? left, CreateTrustedContactRequest? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(CreateTrustedContactRequest? left, CreateTrustedContactRequest? right) => !(left == right);
}
