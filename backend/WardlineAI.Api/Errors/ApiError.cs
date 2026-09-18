namespace WardlineAI.Api.Errors;

// Every error response body: {"error":{"code":"...","message":"..."}}.
public sealed class ApiError : IEquatable<ApiError>
{
    public ApiErrorBody Error { get; init; }

    public ApiError(ApiErrorBody error)
    {
        Error = error;
    }

    public static ApiError Create(string code, string message) => new(new ApiErrorBody(code, message));

    public bool Equals(ApiError? other) =>
        other is not null
        && EqualityComparer<ApiErrorBody>.Default.Equals(Error, other.Error);

    public override bool Equals(object? obj) => Equals(obj as ApiError);

    public override int GetHashCode() => HashCode.Combine(Error);

    public override string ToString() => $"ApiError {{ Error = {Error} }}";

    public static bool operator ==(ApiError? left, ApiError? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ApiError? left, ApiError? right) => !(left == right);
}

public sealed class ApiErrorBody : IEquatable<ApiErrorBody>
{
    public string Code { get; init; }
    public string Message { get; init; }

    public ApiErrorBody(string code, string message)
    {
        Code = code;
        Message = message;
    }

    public bool Equals(ApiErrorBody? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Code, other.Code)
        && EqualityComparer<string>.Default.Equals(Message, other.Message);

    public override bool Equals(object? obj) => Equals(obj as ApiErrorBody);

    public override int GetHashCode() => HashCode.Combine(Code, Message);

    public override string ToString() => $"ApiErrorBody {{ Code = {Code}, Message = {Message} }}";

    public static bool operator ==(ApiErrorBody? left, ApiErrorBody? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ApiErrorBody? left, ApiErrorBody? right) => !(left == right);
}
