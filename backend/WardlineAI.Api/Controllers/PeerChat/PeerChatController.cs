using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Contracts.PeerChat;
using WardlineAI.Api.Services.PeerChat;

namespace WardlineAI.Api.Controllers.PeerChat;

// The one room for parents. Open to an anonymous session, but only while that
// user's stored mode is parent -- checked on the server for every call, so
// hiding the card in the app is a courtesy and not the lock. A person who
// switches to another mode gets 403 from the next request.
[ApiController]
[Route("peer-chat")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
[ServiceFilter(typeof(PeerChatEnabledFilter))]
public class PeerChatController(PeerChatService peerChat, ICurrentUser currentUser) : ControllerBase
{
    // after: only messages newer than this id. Without it, the latest page.
    [HttpGet("messages")]
    [ProducesResponseType<IReadOnlyList<PeerMessageResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> List([FromQuery] long? after, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        await peerChat.RequireParentAsync(userId, cancellationToken);

        return Ok(await peerChat.ListAsync(userId, after, cancellationToken));
    }

    [HttpPost("messages")]
    [ProducesResponseType<PeerMessageResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Post(
        [FromBody] PostPeerMessageRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        await peerChat.RequireParentAsync(userId, cancellationToken);

        var created = await peerChat.PostAsync(userId, request.Text, cancellationToken);

        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPost("messages/{id:long}/report")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Report(long id, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        await peerChat.RequireParentAsync(userId, cancellationToken);
        await peerChat.ReportAsync(userId, id, cancellationToken);

        return NoContent();
    }
}
