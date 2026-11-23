namespace WardlineAI.Api.Entities;

public enum UserRole
{
    User,
    Admin,
}

// Two roles and no more. Everybody is a User -- anonymous sessions included --
// until an operator runs the seed command; nothing reachable over HTTP can
// change a role, which is why there is no "promote" anywhere in the API.
public static class UserRoles
{
    public const string User = "user";
    public const string Admin = "admin";

    public static IReadOnlyList<string> All { get; } = [User, Admin];

    // The JWT claim name. Short rather than the WS-* URI ASP.NET defaults to:
    // MapInboundClaims is off, so the claim arrives under whatever name it was
    // issued with, and RoleClaimType is pointed at this (see
    // AddWardlineAuthentication) so RequireRole works against it.
    public const string ClaimType = "role";

    public static string ToWire(UserRole role) => role switch
    {
        UserRole.User => User,
        UserRole.Admin => Admin,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown user role."),
    };

    public static bool TryParse(string? value, out UserRole role)
    {
        switch (value)
        {
            case User:
                role = UserRole.User;
                return true;
            case Admin:
                role = UserRole.Admin;
                return true;
            default:
                role = default;
                return false;
        }
    }

    public static UserRole Parse(string value) => TryParse(value, out var role)
        ? role
        : throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown user role.");
}
