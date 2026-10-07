using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Data;

namespace WardlineAI.Api.Controllers.Safety;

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
