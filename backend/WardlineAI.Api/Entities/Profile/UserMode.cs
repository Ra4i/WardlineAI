namespace WardlineAI.Api.Entities.Profile;

public enum UserMode
{
    Problem,
    Parent,
}

public static class UserModes
{
    public const string Problem = "problem";
    public const string Parent = "parent";

    public static IReadOnlyList<string> All { get; } = [Problem, Parent];

    public static string ToWire(UserMode mode) => mode switch
    {
        UserMode.Problem => Problem,
        UserMode.Parent => Parent,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown user mode."),
    };

    public static bool TryParse(string? value, out UserMode mode)
    {
        switch (value)
        {
            case Problem:
                mode = UserMode.Problem;
                return true;
            case Parent:
                mode = UserMode.Parent;
                return true;
            default:
                mode = default;
                return false;
        }
    }

    public static UserMode Parse(string value) => TryParse(value, out var mode)
        ? mode
        : throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown user mode.");
}
