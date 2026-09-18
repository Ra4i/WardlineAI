namespace WardlineAI.Api.Contracts.Safety;

public sealed class CrisisResourceResponse : IEquatable<CrisisResourceResponse>
{
    public string Id { get; init; }
    public string Name { get; init; }
    public string? Description { get; init; }
    public string? PhoneNumber { get; init; }
    public string? Url { get; init; }
    public string? Region { get; init; }

    public CrisisResourceResponse(string id, string name, string? description, string? phoneNumber, string? url, string? region)
    {
        Id = id;
        Name = name;
        Description = description;
        PhoneNumber = phoneNumber;
        Url = url;
        Region = region;
    }

    public bool Equals(CrisisResourceResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Id, other.Id)
        && EqualityComparer<string>.Default.Equals(Name, other.Name)
        && EqualityComparer<string?>.Default.Equals(Description, other.Description)
        && EqualityComparer<string?>.Default.Equals(PhoneNumber, other.PhoneNumber)
        && EqualityComparer<string?>.Default.Equals(Url, other.Url)
        && EqualityComparer<string?>.Default.Equals(Region, other.Region);

    public override bool Equals(object? obj) => Equals(obj as CrisisResourceResponse);

    public override int GetHashCode() => HashCode.Combine(Id, Name, Description, PhoneNumber, Url, Region);

    public override string ToString() =>
        $"CrisisResourceResponse {{ Id = {Id}, Name = {Name}, Description = {Description}, "
        + $"PhoneNumber = {PhoneNumber}, Url = {Url}, Region = {Region} }}";

    public static bool operator ==(CrisisResourceResponse? left, CrisisResourceResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(CrisisResourceResponse? left, CrisisResourceResponse? right) => !(left == right);
}
