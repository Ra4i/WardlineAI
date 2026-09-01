using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Tests;

// Lives in the test assembly so the API ships no dummy endpoints, while still
// exercising the conventions a real controller will inherit.
[ApiController]
[Route("test-errors")]
public class ErrorTestController : ControllerBase
{
    public const string InternalDetail = "connection string that must never reach the client";

    public class CreateThingRequest
    {
        [Required]
        public string? Name { get; set; }

        [Range(1, 10)]
        public int Amount { get; set; }
    }

    [HttpPost("validate")]
    public IActionResult Validate([FromBody] CreateThingRequest request) => Ok(request);

    [HttpGet("not-found")]
    public IActionResult ThrowsNotFound() => throw new NotFoundException("Thing 42 was not found.");

    [HttpGet("unauthorized")]
    public IActionResult ThrowsUnauthorized() => throw new UnauthorizedException();

    [HttpGet("forbidden")]
    public IActionResult ThrowsForbidden() => throw new ForbiddenException();

    [HttpGet("boom")]
    public IActionResult ThrowsUnhandled() => throw new InvalidOperationException(InternalDetail);
}
