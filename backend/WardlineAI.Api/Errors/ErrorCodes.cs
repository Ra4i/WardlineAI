namespace WardlineAI.Api.Errors;

public static class ErrorCodes
{
    public const string Validation = "validation_error";
    public const string BadRequest = "bad_request";
    public const string NotFound = "not_found";
    public const string Unauthorized = "unauthorized";
    public const string Forbidden = "forbidden";
    public const string Internal = "internal_error";

    public static string ForStatusCode(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => BadRequest,
        StatusCodes.Status401Unauthorized => Unauthorized,
        StatusCodes.Status403Forbidden => Forbidden,
        StatusCodes.Status404NotFound => NotFound,
        >= 500 => Internal,
        _ => "error",
    };
}
