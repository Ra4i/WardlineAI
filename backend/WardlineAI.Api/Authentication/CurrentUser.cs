using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Authentication;

// Scoped accessor for the caller's anonymous id, so services below the
// controller layer do not each have to reach for HttpContext.
public interface ICurrentUser
{
    Guid? UserId { get; }

    bool IsAuthenticated { get; }

    // Throws UnauthorizedException — a 401 in the standard error shape —
    // rather than a NullReferenceException when called on an anonymous request.
    Guid RequireUserId();
}

public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public Guid? UserId => httpContextAccessor.HttpContext?.User.FindUserId();

    public bool IsAuthenticated => UserId is not null;

    public Guid RequireUserId() => UserId ?? throw new UnauthorizedException();
}
