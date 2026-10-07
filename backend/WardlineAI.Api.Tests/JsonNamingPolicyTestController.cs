using Microsoft.AspNetCore.Mvc;

namespace WardlineAI.Api.Tests;

[ApiController]
[Route("test-json-naming")]
public class JsonNamingPolicyTestController : ControllerBase
{
    public record TestDto(string TaskId, string PhoneNumber, bool IsCompleted, string EntryDate);

    [HttpGet]
    public IActionResult Get() =>
        Ok(new TestDto("t1", "p1", true, "2026-01-01"));
}
