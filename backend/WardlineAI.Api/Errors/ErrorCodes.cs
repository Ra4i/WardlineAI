namespace WardlineAI.Api.Errors;

public static class ErrorCodes
{
    public const string Validation = "validation_error";
    public const string BadRequest = "bad_request";
    public const string NotFound = "not_found";
    public const string Conflict = "conflict";

    // Both are 409s, and they carry different advice: one means "pick another
    // name", the other means "this account already has credentials and they
    // cannot be changed". The client needs to tell them apart without reading
    // the message, so each gets a code of its own.
    public const string UsernameTaken = "username_taken";
    public const string CredentialsAlreadySet = "credentials_already_set";
    public const string SafeModeNeedsContact = "safe_mode_needs_contact";
    public const string Unauthorized = "unauthorized";
    public const string Forbidden = "forbidden";
    public const string PayloadTooLarge = "payload_too_large";
    public const string RateLimited = "rate_limited";
    public const string Internal = "internal_error";

    public static string ForStatusCode(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => BadRequest,
        StatusCodes.Status401Unauthorized => Unauthorized,
        StatusCodes.Status403Forbidden => Forbidden,
        StatusCodes.Status404NotFound => NotFound,
        StatusCodes.Status409Conflict => Conflict,
        StatusCodes.Status413PayloadTooLarge => PayloadTooLarge,
        StatusCodes.Status429TooManyRequests => RateLimited,
        >= 500 => Internal,
        _ => "error",
    };
}
