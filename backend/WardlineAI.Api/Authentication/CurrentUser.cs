using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Authentication;

public interface ICurrentUser
{
    Guid? UserId { get; }

    bool IsAuthenticated { get; }

    Guid RequireUserId();
}

public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public Guid? UserId => httpContextAccessor.HttpContext?.User.FindUserId();

    public bool IsAuthenticated => UserId is not null;

    public Guid RequireUserId() => UserId ?? throw new UnauthorizedException();
}
