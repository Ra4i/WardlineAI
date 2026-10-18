using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Contracts.Education;
using WardlineAI.Api.Data;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Controllers.Education;

[ApiController]
[Route("education")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class EducationalContentController(WardlineDbContext database, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<EducationalContentResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetForMode([FromQuery] string? mode, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        string? resolvedMode;

        if (string.IsNullOrWhiteSpace(mode))
        {
            var ownMode = await database.Users
                .Where(user => user.Id == userId)
                .Select(user => user.Mode)
                .FirstOrDefaultAsync(cancellationToken);

            resolvedMode = ownMode is { } chosen ? UserModes.ToWire(chosen) : null;
        }
        else if (UserModes.TryParse(mode, out var parsed))
        {
            resolvedMode = UserModes.ToWire(parsed);
        }
        else
        {
            throw new ValidationException($"mode must be one of {string.Join(", ", UserModes.All)}.");
        }

        if (resolvedMode is null)
        {
            return Ok(Array.Empty<EducationalContentResponse>());
        }

        var published = await database.EducationalContent
            .Where(content => content.IsPublished)
            .ToListAsync(cancellationToken);

        var forMode = published
            .Where(content => content.TargetModes.Count == 0 || content.TargetModes.Contains(resolvedMode))
            .OrderBy(content => content.Category, StringComparer.Ordinal)
            .ThenBy(content => content.DisplayOrder)
            .ThenBy(content => content.Title, StringComparer.Ordinal)
            .Select(Describe)
            .ToList();

        return Ok(forMode);
    }

    private static EducationalContentResponse Describe(EducationalContent content)
    {
        using var document = JsonDocument.Parse(content.Body);

        return new EducationalContentResponse(
            content.Id.ToString(),
            content.Title,
            content.Slug,
            EducationalContentTypes.ToWire(content.ContentType),
            document.RootElement.Clone(),
            content.Category);
    }
}
