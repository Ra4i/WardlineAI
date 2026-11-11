namespace WardlineAI.Api.Authentication;

public static class AuthorizationPolicies
{
    public const string AnonymousSession = "AnonymousSession";

    // A session plus the role claim that only POST /auth/login issues, and only
    // for an account the database calls an admin.
    public const string AdminOnly = "AdminOnly";
}
