using Microsoft.AspNetCore.Mvc;

namespace WardlineAI.Api.Tests;

// Lives in the test assembly for the same reason ErrorTestController does —
// it exercises a real controller response without shipping a dummy endpoint.
//
// TestDto carries no [JsonPropertyName] attributes at all. That is the whole
// point: its response only comes back camelCased if the global naming policy
// configured in Program.cs is actually applied to controller output, not
// merely present in the DI container.
[ApiController]
[Route("test-json-naming")]
public class JsonNamingPolicyTestController : ControllerBase
{
    public record TestDto(string TaskId, string PhoneNumber, bool IsCompleted, string EntryDate);

    [HttpGet]
    public IActionResult Get() =>
        Ok(new TestDto("t1", "p1", true, "2026-01-01"));
}
