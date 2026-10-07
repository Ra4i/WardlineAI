using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace WardlineAI.Api.Tests;

[Collection(nameof(PostgresCollection))]
public class RiskAssessmentScoringTests(PostgresFixture fixture)
{
    private WardlineApiFactory CreateFactory(HttpMessageHandler? ai = null) =>
        new(connectionString: fixture.ConnectionString, aiHandler: ai);

    [Fact]
    public async Task A_submission_comes_back_scored_in_the_same_request()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var submitted = await SubmitAtAsync(client, 1);

        Assert.True(submitted.Scored);
        Assert.NotNull(submitted.Score);
        Assert.Equal(RiskLevels.Moderate, submitted.Level);
    }

    [Fact]
    public async Task The_score_and_level_are_persisted_on_the_row()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var submitted = await SubmitAtAsync(client, 1);
        var assessment = await LoadAsync(submitted.AssessmentId);

        Assert.Equal(submitted.Score, assessment.Score);
        Assert.Equal(submitted.Level, assessment.RiskLevel);
    }

    [Theory]
    [InlineData(0, RiskLevels.Low)]
    [InlineData(1, RiskLevels.Moderate)]
    [InlineData(3, RiskLevels.High)]
    public async Task Every_documented_answer_value_reports_its_level(int value, string expectedLevel)
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var submitted = await SubmitAtAsync(client, value);

        Assert.Equal(expectedLevel, submitted.Level);

        var assessment = await LoadAsync(submitted.AssessmentId);
        Assert.Equal(expectedLevel, assessment.RiskLevel);
    }

    [Fact]
    public async Task Submitting_never_calls_the_ai_service()
    {
        var ai = FakeAiService.Failing(HttpStatusCode.InternalServerError);
        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);

        var submitted = await SubmitAtAsync(client, 1);

        Assert.True(submitted.Scored);
        Assert.Equal(0, ai.Calls);
    }

    [Fact]
    public async Task The_retry_route_returns_what_was_already_stored()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var submitted = await SubmitAtAsync(client, 1);

        var again = await ReadAsync(await client.PostAsync(
            $"/risk-assessment/{submitted.AssessmentId}/score", null));

        Assert.Equal(submitted.Score, again.Score);
        Assert.Equal(submitted.Level, again.Level);
    }

    [Fact]
    public async Task Another_persons_assessment_cannot_be_read_back()
    {
        using var factory = CreateFactory();
        var owner = await SignedInAsync(factory);
        var submitted = await SubmitAtAsync(owner, 1);

        var stranger = await SignedInAsync(factory);
        var response = await stranger.PostAsync($"/risk-assessment/{submitted.AssessmentId}/score", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_assessment_is_not_found()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        var response = await client.PostAsync($"/risk-assessment/{Guid.NewGuid()}/score", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_retry_route_requires_a_session()
    {
        using var factory = CreateFactory();

        var response = await factory.CreateClient()
            .PostAsync($"/risk-assessment/{Guid.NewGuid()}/score", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static async Task<RiskAssessmentSubmittedResponse> SubmitAtAsync(HttpClient client, int value)
    {
        var questions = await client.GetFromJsonAsync<RiskAssessmentQuestionsResponse>(
            "/risk-assessment/questions");

        Assert.NotNull(questions);

        var answers = questions.Questions
            .Select(question => new
            {
                questionId = question.Id,
                value = question.Options.Single(option => option.Value == value).Value,
            })
            .ToArray();

        var response = await client.PostAsJsonAsync("/risk-assessment/submit", new { answers });

        return await ReadAsync(response);
    }

    private static async Task<RiskAssessmentSubmittedResponse> ReadAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<RiskAssessmentSubmittedResponse>();

        Assert.NotNull(body);

        return body;
    }

    private async Task<RiskAssessment> LoadAsync(string assessmentId)
    {
        await using var context = fixture.CreateContext();

        return await context.RiskAssessments.SingleAsync(row => row.Id == Guid.Parse(assessmentId));
    }

    private static async Task<HttpClient> SignedInAsync(WardlineApiFactory factory)
    {
        var client = factory.CreateClient();

        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        return client;
    }
}
