using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace WardlineAI.Api.Tests;

// Submit → score → persist, end to end through the real endpoint.
//
// What a given answer set scores is ScoringServiceTests.cs's job, against the
// method directly. What is tested here is everything the controller is
// responsible for around it: that a submission comes back scored in the same
// request/response cycle, that the row is written with exactly that score and
// level, and that the retry route kept for API compatibility just reads it
// back rather than rescoring.
//
// There is no "AI service unreachable" scenario any more — scoring is a
// synchronous, in-process call to ScoringService, not a network request — so
// the fakes here exist only to prove that submission never reaches for one.
[Collection(nameof(PostgresCollection))]
public class RiskAssessmentScoringTests(PostgresFixture fixture)
{
    private WardlineApiFactory CreateFactory(HttpMessageHandler? ai = null) =>
        new(connectionString: fixture.ConnectionString, aiHandler: ai);

    // ---- The flow that works ------------------------------------------------

    [Fact]
    public async Task A_submission_comes_back_scored_in_the_same_request()
    {
        using var factory = CreateFactory();
        var client = await SignedInAsync(factory);

        // Every question answered at value 1 — the documented moderate case,
        // the same as ScoringServiceTests.Answers_one_step_above_the_floor_read_moderate.
        var submitted = await SubmitAtAsync(client, 1);

        Assert.True(submitted.Scored);
        Assert.NotNull(submitted.Score);
        Assert.Equal(RiskLevels.Moderate, submitted.Level);
    }

    // The task's completion check: one row, score and level populated, within
    // one request/response cycle.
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

    // The three documented cases: best possible, one step above the floor,
    // one step below the ceiling — mirrors ScoringServiceTests' own level
    // tests, end to end through the endpoint rather than against the method.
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

    // Scoring is local now — proves it rather than assuming it, so a
    // regression that reintroduced a network call would fail loudly here
    // instead of only showing up as latency.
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

    // ---- The retry route, kept for API compatibility -------------------------

    // A stored score is a record of what the user was told. Re-scoring it
    // would let a later change to the weights silently rewrite that — the
    // route only ever reads back what Submit already computed.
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

        // A different anonymous session: whether that id exists is not
        // something to confirm to someone who cannot read it.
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

    // ---- Helpers ------------------------------------------------------------

    // Every active question answered at the same value — mirrors
    // ScoringServiceTests.AnswersAt, through the wire rather than against the
    // method directly.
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
