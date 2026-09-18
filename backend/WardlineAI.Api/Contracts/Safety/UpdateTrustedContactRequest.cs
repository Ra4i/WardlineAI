namespace WardlineAI.Api.Contracts.Safety;

// Absent means "leave alone", the same rule PATCH /preferences and PATCH
// /diary-entries/{id} follow. Email is the one field with a documented way to
// clear it: an explicit empty string removes it, since null already means
// "not part of this change" — see Note on UpdateDiaryEntryRequest for the same
// pattern.
public sealed class UpdateTrustedContactRequest : IEquatable<UpdateTrustedContactRequest>
{
    public string? Name { get; init; }
    public string? PhoneNumber { get; init; }
    public string? Email { get; init; }
    public string? Relationship { get; init; }
    public int? Priority { get; init; }

    public UpdateTrustedContactRequest(string? name, string? phoneNumber, string? email, string? relationship, int? priority)
    {
        Name = name;
        PhoneNumber = phoneNumber;
        Email = email;
        Relationship = relationship;
        Priority = priority;
    }

    public bool Equals(UpdateTrustedContactRequest? other) =>
        other is not null
        && EqualityComparer<string?>.Default.Equals(Name, other.Name)
        && EqualityComparer<string?>.Default.Equals(PhoneNumber, other.PhoneNumber)
        && EqualityComparer<string?>.Default.Equals(Email, other.Email)
        && EqualityComparer<string?>.Default.Equals(Relationship, other.Relationship)
        && EqualityComparer<int?>.Default.Equals(Priority, other.Priority);

    public override bool Equals(object? obj) => Equals(obj as UpdateTrustedContactRequest);

    public override int GetHashCode() => HashCode.Combine(Name, PhoneNumber, Email, Relationship, Priority);

    public override string ToString() =>
        $"UpdateTrustedContactRequest {{ Name = {Name}, PhoneNumber = {PhoneNumber}, Email = {Email}, "
        + $"Relationship = {Relationship}, Priority = {Priority} }}";

    public static bool operator ==(UpdateTrustedContactRequest? left, UpdateTrustedContactRequest? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(UpdateTrustedContactRequest? left, UpdateTrustedContactRequest? right) => !(left == right);
}
