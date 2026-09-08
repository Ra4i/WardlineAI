using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Contracts.Education;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities.Education;
using WardlineAI.Api.Entities.Profile;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Controllers.Education;

// The content library, filtered to one mode — TASK-029. Nothing here writes
// anything: the library is rows, curated the same way Badge and
// RiskAssessmentQuestion are, by seed data and, later, plain SQL rather than
// an admin API this MVP does not need yet.
[ApiController]
[Route("education")]
[Authorize(AuthorizationPolicies.AnonymousSession)]
public class EducationalContentController(WardlineDbContext database, ICurrentUser currentUser) : ControllerBase
{
    // mode is optional, the same arrangement ProgressController's range
    // follows: omitted, it falls back to the caller's own stored mode — the
    // literal reading of "filtered to the requesting user's mode" — and an
    // account that has not chosen one yet sees an empty library rather than
    // a guess at what they'd want.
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

        // Read into memory before filtering by mode: the library is small
        // and curated, and TargetModes is a jsonb list rather than a column
        // Postgres can index or filter on directly — the same "small
        // reference table, filtered in C#" arrangement RiskAssessmentQuestion
        // uses for its own IsActive/DisplayOrder read, one step further
        // because this filter also needs the app's own containment rule
        // (empty means unrestricted).
        var published = await database.EducationalContent
            .Where(content => content.IsPublished)
            .ToListAsync(cancellationToken);

        var forMode = published
            .Where(content => content.TargetModes.Count == 0 || content.TargetModes.Contains(resolvedMode))
            .OrderBy(content => content.Category, StringComparer.Ordinal)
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
