using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Contracts.Admin;
using WardlineAI.Api.Data;
using WardlineAI.Api.Entities.Education;
using WardlineAI.Api.Errors;
using WardlineAI.Api.Services.Education;

namespace WardlineAI.Api.Controllers.Admin;

// Education content management, so an administrator can publish without a
// redeploy. Everything here is behind AdminOnly, which needs the role claim
// that only POST /auth/login issues and only for an admin account: an
// anonymous session token gets a 403 however valid it is.
//
// The public GET /education is untouched by this controller and still returns
// only published rows, so an unpublished draft is invisible to the app.
[ApiController]
[Route("admin/education")]
[Authorize(AuthorizationPolicies.AdminOnly)]
public class AdminEducationController(WardlineDbContext database, TimeProvider clock) : ControllerBase
{
    // Everything, published or not, in the order the app would show it.
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AdminEducationResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var rows = await database.EducationalContent
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var ordered = rows
            .OrderBy(content => content.Category, StringComparer.Ordinal)
            .ThenBy(content => content.DisplayOrder)
            .ThenBy(content => content.Title, StringComparer.Ordinal)
            .Select(Describe)
            .ToList();

        return Ok(ordered);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AdminEducationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(Describe(await FindAsync(id, cancellationToken)));

    [HttpPost]
    [ProducesResponseType<AdminEducationResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] AdminEducationRequest? request, CancellationToken cancellationToken)
    {
        var validated = AdminEducationValidator.Validate(request);

        await RefuseTakenSlugAsync(validated.Slug, exceptId: null, cancellationToken);

        var now = clock.GetUtcNow();

        var content = new EducationalContent
        {
            Title = validated.Title,
            Slug = validated.Slug,
            ContentType = validated.ContentType,
            Body = validated.Body,
            TargetModes = validated.TargetModes,
            Category = validated.Category,
            DisplayOrder = validated.DisplayOrder,
            IsPublished = validated.IsPublished,
            CreatedAt = now,
            UpdatedAt = now,
        };

        database.EducationalContent.Add(content);

        await SaveAsync(cancellationToken);

        var described = Describe(content);

        return CreatedAtAction(nameof(Get), new { id = content.Id }, described);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<AdminEducationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        Guid id, [FromBody] AdminEducationRequest? request, CancellationToken cancellationToken)
    {
        var content = await FindAsync(id, cancellationToken);

        RefuseSeederOwned(content);

        var validated = AdminEducationValidator.Validate(request);

        await RefuseTakenSlugAsync(validated.Slug, exceptId: id, cancellationToken);

        content.Title = validated.Title;
        content.Slug = validated.Slug;
        content.ContentType = validated.ContentType;
        content.Body = validated.Body;
        content.TargetModes = validated.TargetModes;
        content.Category = validated.Category;
        content.DisplayOrder = validated.DisplayOrder;
        content.IsPublished = validated.IsPublished;
        content.UpdatedAt = clock.GetUtcNow();

        await SaveAsync(cancellationToken);

        return Ok(Describe(content));
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var content = await FindAsync(id, cancellationToken);

        RefuseSeederOwned(content);

        database.EducationalContent.Remove(content);

        await database.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    private async Task<EducationalContent> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await database.EducationalContent.FirstOrDefaultAsync(
            content => content.Id == id, cancellationToken)
        ?? throw new NotFoundException("No educational content with that id.");

    // A substance row is listed and can be read, so an admin can see what the
    // app shows, but it is rewritten from substances.json on every startup.
    // Editing or deleting one here would last until the next restart, so it is
    // refused with the reason rather than quietly undone later.
    private static void RefuseSeederOwned(EducationalContent content)
    {
        if (!AdminEducationValidator.IsWritable(content.ContentType))
        {
            throw new ValidationException(
                "This item is part of the drug A–Z, which the API rewrites from the bundled "
                + "substances.json every time it starts. A change made here would be reverted on the "
                + "next restart. Edit that file and redeploy instead.");
        }
    }

    // The slug index is unique across every content type, so a clash would
    // otherwise surface as a DbUpdateException. Checked first so the answer is
    // a 409 that names the problem.
    private async Task RefuseTakenSlugAsync(
        string? slug, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (slug is null)
        {
            return;
        }

        var taken = await database.EducationalContent
            .AsNoTracking()
            .AnyAsync(
                content => content.Slug == slug && (exceptId == null || content.Id != exceptId),
                cancellationToken);

        if (taken)
        {
            throw new ConflictException($"Another item already uses the slug '{slug}'.");
        }
    }

    // The unique index is still the authority: two admins saving the same slug
    // at once would both pass the check above and one would lose here.
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException(
                "That slug was taken while this was being saved. Try again with a different slug.");
        }
    }

    private static AdminEducationResponse Describe(EducationalContent content)
    {
        using var document = JsonDocument.Parse(content.Body);

        return new AdminEducationResponse(
            content.Id.ToString(),
            content.Title,
            content.Slug,
            EducationalContentTypes.ToWire(content.ContentType),
            document.RootElement.Clone(),
            content.TargetModes,
            content.Category,
            content.DisplayOrder,
            content.IsPublished,
            !AdminEducationValidator.IsWritable(content.ContentType),
            content.CreatedAt,
            content.UpdatedAt);
    }
}
