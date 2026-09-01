using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace WardlineAI.Api.Tests;

public class ErrorShapeTests
{
    [Fact]
    public async Task Unmatched_route_returns_the_standard_404_shape()
    {
        using var factory = new WardlineApiFactory();

        var response = await factory.CreateClient().GetAsync("/no-such-route");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var (code, _) = await ReadErrorAsync(response);
        Assert.Equal("not_found", code);
    }

    [Fact]
    public async Task NotFoundException_returns_404_with_its_message()
    {
        using var factory = new WardlineApiFactory();

        var response = await factory.CreateClient().GetAsync("/test-errors/not-found");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var (code, message) = await ReadErrorAsync(response);
        Assert.Equal("not_found", code);
        Assert.Equal("Thing 42 was not found.", message);
    }

    [Fact]
    public async Task Model_validation_failure_returns_400_in_the_standard_shape()
    {
        using var factory = new WardlineApiFactory();

        // Name is missing and Amount is outside the allowed range.
        var payload = new StringContent(
            """{"amount": 99}""",
            Encoding.UTF8,
            "application/json");

        var response = await factory.CreateClient().PostAsync("/test-errors/validate", payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var (code, message) = await ReadErrorAsync(response);
        Assert.Equal("validation_error", code);
        Assert.NotEmpty(message);
    }

    [Fact]
    public async Task Malformed_json_returns_400_in_the_standard_shape()
    {
        using var factory = new WardlineApiFactory();

        var payload = new StringContent("{not json", Encoding.UTF8, "application/json");

        var response = await factory.CreateClient().PostAsync("/test-errors/validate", payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var (code, _) = await ReadErrorAsync(response);
        Assert.Contains(code, new[] { "validation_error", "bad_request" });
    }

    [Fact]
    public async Task Unhandled_exception_returns_500_and_leaks_nothing()
    {
        using var factory = new WardlineApiFactory();

        var response = await factory.CreateClient().GetAsync("/test-errors/boom");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var (code, message) = await ReadErrorAsync(response);
        Assert.Equal("internal_error", code);
        Assert.Equal("An unexpected error occurred.", message);

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(ErrorTestController.InternalDetail, body);
        Assert.DoesNotContain(nameof(InvalidOperationException), body);
    }

    [Theory]
    [InlineData("/test-errors/unauthorized", HttpStatusCode.Unauthorized, "unauthorized")]
    [InlineData("/test-errors/forbidden", HttpStatusCode.Forbidden, "forbidden")]
    public async Task Auth_failures_return_their_status_in_the_standard_shape(
        string path, HttpStatusCode expectedStatus, string expectedCode)
    {
        using var factory = new WardlineApiFactory();

        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(expectedStatus, response.StatusCode);
        var (code, _) = await ReadErrorAsync(response);
        Assert.Equal(expectedCode, code);
    }

    private static async Task<(string Code, string Message)> ReadErrorAsync(HttpResponseMessage response)
    {
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        var error = payload.GetProperty("error");

        return (error.GetProperty("code").GetString()!, error.GetProperty("message").GetString()!);
    }
}
