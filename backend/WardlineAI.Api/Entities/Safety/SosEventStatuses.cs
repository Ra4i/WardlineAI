namespace WardlineAI.Api.Entities.Safety;

public static class SosEventStatuses
{
    public const string Triggered = "triggered";
}

public static class SosNotificationStatuses
{
    public const string NotApplicable = "not_applicable";

    public const string Pending = "pending";

    public const string Sent = "sent";

    public const string Failed = "failed";
}

public static class SosEventSources
{
    public const string SafeModeInactivity = "safe_mode_inactivity";
}
