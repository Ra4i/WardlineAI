namespace WardlineAI.Api.Errors;

// Every error response body: {"error":{"code":"...","message":"..."}}.
public sealed record ApiError(ApiErrorBody Error)
{
    public static ApiError Create(string code, string message) => new(new ApiErrorBody(code, message));
}

public sealed record ApiErrorBody(string Code, string Message);
