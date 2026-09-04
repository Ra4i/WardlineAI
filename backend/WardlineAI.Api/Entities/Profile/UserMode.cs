namespace WardlineAI.Api.Entities.Profile;

// Which of the three journeys a user is on. Drives the dashboard they land on
// and the persona the AI service answers with, so downstream code branches on
// this — it must stay a closed set, never free text.
public enum UserMode
{
    Problem,
    Parent,
    Friend,
}

// The wire and storage spelling of UserMode. Kept in one place so the API
// contract, the column values and the CHECK constraint cannot drift apart.
public static class UserModes
{
    public const string Problem = "problem";
    public const string Parent = "parent";
    public const string Friend = "friend";

    public static IReadOnlyList<string> All { get; } = [Problem, Parent, Friend];

    public static string ToWire(UserMode mode) => mode switch
    {
        UserMode.Problem => Problem,
        UserMode.Parent => Parent,
        UserMode.Friend => Friend,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown user mode."),
    };

    // Case-sensitive on purpose: the API accepts exactly the three documented
    // values, so a client sending "Problem" is corrected now rather than
    // discovering the inconsistency later.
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
            case Friend:
                mode = UserMode.Friend;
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
