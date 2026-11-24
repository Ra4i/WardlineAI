using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Contracts.PeerChat;
using WardlineAI.Api.Services.PeerChat;

namespace WardlineAI.Api.Controllers.PeerChat;

// Moderation of the parents' room: see what has been reported, remove a
// message. Behind AdminOnly like the education admin, so an anonymous session
// token gets 403. There is no way here to see who wrote or reported anything.
[ApiController]
[Route("admin/peer-chat")]
[Authorize(AuthorizationPolicies.AdminOnly)]
[ServiceFilter(typeof(PeerChatEnabledFilter))]
public class AdminPeerChatController(PeerChatService peerChat) : ControllerBase
{
    [HttpGet("reported")]
    [ProducesResponseType<IReadOnlyList<AdminPeerMessageResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Reported(CancellationToken cancellationToken) =>
        Ok(await peerChat.ListReportedAsync(cancellationToken));

    [HttpDelete("messages/{id:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken)
    {
        await peerChat.DeleteAsync(id, cancellationToken);

        return NoContent();
    }
}
