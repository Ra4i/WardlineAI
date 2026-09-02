namespace WardlineAI.Api.Authentication;

public static class AuthorizationPolicies
{
    // Applied by a bare [Authorize]: a valid, unexpired session token whose
    // subject parses as a GUID. Registered as the default policy in
    // AddWardlineAuthentication.
    public const string AnonymousSession = "AnonymousSession";
}
