using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Controllers.Safety;

// Crisis centre contacts and national helplines — seeded once in TASK-002 and
// read here, never written. This is the whole of what the SOS screen depends
// on the network for; everything else it needs (the bundled fallback copy) is
// already on the device — see the MAUI client's CrisisResourcesService.
[ApiController]
[Route("crisis-resources")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class CrisisResourcesController(WardlineDbContext database) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CrisisResourceResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var resources = await database.CrisisResources
            .Where(resource => resource.IsActive)
            .OrderBy(resource => resource.Region)
            .ThenBy(resource => resource.Name)
            .ToListAsync(cancellationToken);

        return Ok(resources.Select(Describe).ToList());
    }

    private static CrisisResourceResponse Describe(CrisisResource resource) =>
        new(
            resource.Id.ToString(),
            resource.Name,
            resource.Description,
            resource.PhoneNumber,
            resource.Url,
            resource.Region);
}
