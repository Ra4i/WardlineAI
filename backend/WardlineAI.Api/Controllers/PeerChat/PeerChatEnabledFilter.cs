using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Controllers.PeerChat;

// PeerChat:Enabled = false makes the whole feature answer 404, as if it had
// never been built. Runs after authorization, so the answer to someone who is
// not signed in is still 401.
public sealed class PeerChatEnabledFilter(IOptions<PeerChatOptions> options) : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        if (!options.Value.Enabled)
        {
            throw new NotFoundException();
        }
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
