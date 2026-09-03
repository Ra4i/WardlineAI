using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WardlineAI.Api.Contracts;
using WardlineAI.Api.Entities;

namespace WardlineAI.Api.Tests;

// Submit → score → persist, with the AI service mocked at the transport.
//
// The scoring method is not tested here; it belongs to the Python service and
// its pytest suite. What is tested is everything this backend is responsible
// for: forwarding the stored answers, writing back only a level it recognises,
// and leaving an assessment visibly pending when the service cannot be reached.
[Collection(nameof(PostgresCollection))]
public class RiskAssessmentScoringTests(PostgresFixture fixture)
{
    private WardlineApiFactory CreateFactory(HttpMessageHandler? ai = null) =>
        new(connectionString: fixture.ConnectionString, aiHandler: ai);

    // ---- The flow that works ------------------------------------------------

    [Fact]
    public async Task A_submission_comes_back_scored_in_the_same_request()
    {
        var ai = FakeAiService.Scoring(42, RiskLevels.Moderate);
        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);

        var submitted = await SubmitAsync(client);

        Assert.True(submitted.Scored);
        Assert.Equal(42, submitted.Score);
        Assert.Equal(RiskLevels.Moderate, submitted.Level);
    }

    // The task's completion check: one row, score and level populated, within
    // one request/response cycle.
    [Fact]
    public async Task The_score_and_level_are_persisted_on_the_row()
    {
        var ai = FakeAiService.Scoring(77, RiskLevels.High);
        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);

        var submitted = await SubmitAsync(client);
        var assessment = await LoadAsync(submitted.AssessmentId);

        Assert.Equal(77, assessment.Score);
        Assert.Equal(RiskLevels.High, assessment.RiskLevel);
    }

    [Theory]
    [InlineData(5, RiskLevels.Low)]
    [InlineData(45, RiskLevels.Moderate)]
    [InlineData(90, RiskLevels.High)]
    public async Task Every_level_the_ai_service_can_return_is_stored(int score, string level)
    {
        var ai = FakeAiService.Scoring(score, level);
        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);

        var assessment = await LoadAsync((await SubmitAsync(client)).AssessmentId);

        Assert.Equal(score, assessment.Score);
        Assert.Equal(level, assessment.RiskLevel);
    }

    // Each answer must reach the scorer carrying its own dimension, or the
    // service cannot weight it — the reason TASK-010 stores it that way.
    [Fact]
    public async Task Every_stored_answer_is_forwarded_with_its_dimension()
    {
        var ai = FakeAiService.Scoring(50, RiskLevels.Moderate);
        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);

        var submitted = await SubmitAsync(client);
        var stored = AssessmentAnswers.FromJson((await LoadAsync(submitted.AssessmentId)).Answers);

        var forwarded = ai.LastRequest().GetProperty("answers").EnumerateArray().ToList();

        Assert.Equal(stored.Answers.Count, forwarded.Count);
        Assert.Equal(
            stored.Answers.Select(answer => answer.Dimension),
            forwarded.Select(answer => answer.GetProperty("dimension").GetString()));
        Assert.Equal(
            stored.Answers.Select(answer => answer.Value),
            forwarded.Select(answer => answer.GetProperty("value").GetInt32()));

        // All six dimensions, so the service can apply every weight it has.
        Assert.Equal(
            RiskDimensions.All.Order(),
            forwarded.Select(answer => answer.GetProperty("dimension").GetString()!).Distinct().Order());
    }

    [Fact]
    public async Task Scoring_happens_once_per_submission()
    {
        var ai = FakeAiService.Scoring(42, RiskLevels.Moderate);
        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);

        await SubmitAsync(client);

        Assert.Equal(1, ai.Calls);
    }

    // ---- When the AI service cannot score -----------------------------------

    [Fact]
    public async Task An_unreachable_ai_service_still_stores_the_questionnaire()
    {
        using var factory = CreateFactory(FakeAiService.Unreachable());
        var client = await SignedInAsync(factory);

        var response = await PostSubmissionAsync(client);

        // MUST NOT BREAK: the ten minutes the user spent are not lost because a
        // service they never heard of is down.
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var submitted = await ReadAsync(response);
        var assessment = await LoadAsync(submitted.AssessmentId);

        Assert.Equal(12, AssessmentAnswers.FromJson(assessment.Answers).Answers.Count);
    }

    [Fact]
    public async Task An_unreachable_ai_service_leaves_the_assessment_pending()
    {
        using var factory = CreateFactory(FakeAiService.Unreachable());
        var client = await SignedInAsync(factory);

        var submitted = await SubmitAsync(client);

        Assert.False(submitted.Scored);
        Assert.Null(submitted.Score);
        Assert.Null(submitted.Level);

        var assessment = await LoadAsync(submitted.AssessmentId);

        // Pending, not "low": an unscored assessment must not be readable as a
        // measured one.
        Assert.Equal(RiskLevels.Pending, assessment.RiskLevel);
        Assert.Null(assessment.Score);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task A_failing_ai_service_leaves_the_assessment_pending(HttpStatusCode status)
    {
        using var factory = CreateFactory(FakeAiService.Failing(status));
        var client = await SignedInAsync(factory);

        var submitted = await SubmitAsync(client);

        Assert.False(submitted.Scored);
        Assert.Equal(RiskLevels.Pending, (await LoadAsync(submitted.AssessmentId)).RiskLevel);
    }

    // The service is up and has read the answers, but cannot score them. Still
    // pending — but this one will fail identically on every retry.
    [Fact]
    public async Task An_answer_set_the_ai_service_refuses_leaves_the_assessment_pending()
    {
        using var factory = CreateFactory(FakeAiService.Refusing());
        var client = await SignedInAsync(factory);

        var submitted = await SubmitAsync(client);

        Assert.False(submitted.Scored);
        Assert.Equal(RiskLevels.Pending, (await LoadAsync(submitted.AssessmentId)).RiskLevel);
    }

    // A level this backend cannot interpret is not written into risk_level,
    // where everything downstream would read it as a clinical judgement.
    [Theory]
    [InlineData("catastrophic")]
    [InlineData("LOW")]
    [InlineData("")]
    [InlineData("pending")]
    public async Task A_level_the_backend_does_not_recognise_is_refused(string level)
    {
        using var factory = CreateFactory(FakeAiService.Scoring(50, level));
        var client = await SignedInAsync(factory);

        var submitted = await SubmitAsync(client);
        var assessment = await LoadAsync(submitted.AssessmentId);

        Assert.False(submitted.Scored);
        Assert.Equal(RiskLevels.Pending, assessment.RiskLevel);
        Assert.Null(assessment.Score);
    }

    [Fact]
    public async Task A_response_that_is_not_a_score_leaves_the_assessment_pending()
    {
        using var factory = CreateFactory(FakeAiService.Returning(new { nothing = "useful" }));
        var client = await SignedInAsync(factory);

        Assert.False((await SubmitAsync(client)).Scored);
    }

    // ---- Retrying a pending score -------------------------------------------

    [Fact]
    public async Task A_pending_assessment_can_be_scored_by_retrying()
    {
        using var down = CreateFactory(FakeAiService.Unreachable());
        var client = await SignedInAsync(down);

        var submitted = await SubmitAsync(client);
        Assert.False(submitted.Scored);

        // The service comes back. Same session, same assessment — nothing is
        // re-submitted, so no second row is created.
        var ai = FakeAiService.Scoring(64, RiskLevels.High);
        using var up = CreateFactory(ai);
        var retryClient = await SignedInAsync(up, reusing: client);

        var scored = await ReadAsync(await retryClient.PostAsync(
            $"/risk-assessment/{submitted.AssessmentId}/score", null));

        Assert.True(scored.Scored);
        Assert.Equal(64, scored.Score);
        Assert.Equal(RiskLevels.High, scored.Level);

        var assessment = await LoadAsync(submitted.AssessmentId);
        Assert.Equal(64, assessment.Score);
        Assert.Equal(RiskLevels.High, assessment.RiskLevel);
    }

    [Fact]
    public async Task Retrying_does_not_create_a_second_assessment()
    {
        using var down = CreateFactory(FakeAiService.Unreachable());
        var client = await SignedInAsync(down);

        var userId = await CurrentUserIdAsync(client);
        var submitted = await SubmitAsync(client);

        using var up = CreateFactory(FakeAiService.Scoring(20, RiskLevels.Low));
        var retryClient = await SignedInAsync(up, reusing: client);

        await retryClient.PostAsync($"/risk-assessment/{submitted.AssessmentId}/score", null);

        await using var context = fixture.CreateContext();
        Assert.Equal(1, await context.RiskAssessments.CountAsync(row => row.UserId == userId));
    }

    // A stored score is a record of what the user was told. Rescoring it would
    // let a later change to the weights silently rewrite that.
    [Fact]
    public async Task An_already_scored_assessment_is_not_scored_again()
    {
        var ai = FakeAiService.Scoring(30, RiskLevels.Moderate);
        using var factory = CreateFactory(ai);
        var client = await SignedInAsync(factory);

        var submitted = await SubmitAsync(client);
        Assert.Equal(1, ai.Calls);

        var again = await ReadAsync(await client.PostAsync(
            $"/risk-assessment/{submitted.AssessmentId}/score", null));

        Assert.Equal(1, ai.Calls);
        Assert.Equal(30, again.Score);
        Assert.Equal(RiskLevels.Moderate, again.Level);
    }

    [Fact]
    public async Task Another_persons_assessment_cannot_be_scored()
    {
        using var factory = CreateFactory(FakeAiService.Unreachable());
        var owner = await SignedInAsync(factory);
        var submitted = await SubmitAsync(owner);

        // A different anonymous session: whether that id exists is not
        // something to confirm to someone who cannot read it.
        var stranger = await SignedInAsync(factory);
        var response = await stranger.PostAsync($"/risk-assessment/{submitted.AssessmentId}/score", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_assessment_is_not_found()
    {
        using var factory = CreateFactory(FakeAiService.Scoring(10, RiskLevels.Low));
        var client = await SignedInAsync(factory);

        var response = await client.PostAsync($"/risk-assessment/{Guid.NewGuid()}/score", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Scoring_requires_a_session()
    {
        using var factory = CreateFactory(FakeAiService.Scoring(10, RiskLevels.Low));

        var response = await factory.CreateClient()
            .PostAsync($"/risk-assessment/{Guid.NewGuid()}/score", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---- Helpers ------------------------------------------------------------

    private static async Task<RiskAssessmentSubmittedResponse> SubmitAsync(HttpClient client)
    {
        var response = await PostSubmissionAsync(client);
        response.EnsureSuccessStatusCode();

        return await ReadAsync(response);
    }

    private static async Task<HttpResponseMessage> PostSubmissionAsync(HttpClient client)
    {
        var questions = await client.GetFromJsonAsync<RiskAssessmentQuestionsResponse>(
            "/risk-assessment/questions");

        Assert.NotNull(questions);

        var answers = questions.Questions
            .Select(question => new { questionId = question.Id, value = question.Options[0].Value })
            .ToArray();

        return await client.PostAsJsonAsync("/risk-assessment/submit", new { answers });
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

    private static async Task<Guid> CurrentUserIdAsync(HttpClient client)
    {
        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");

        return Guid.Parse(profile!.UserId);
    }

    // reusing carries an existing session's token onto a client from another
    // factory, which is how "the AI service came back up" is simulated without
    // the user signing in again.
    private static async Task<HttpClient> SignedInAsync(
        WardlineApiFactory factory, HttpClient? reusing = null)
    {
        var client = factory.CreateClient();

        if (reusing is not null)
        {
            client.DefaultRequestHeaders.Authorization = reusing.DefaultRequestHeaders.Authorization;

            return client;
        }

        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        return client;
    }
}
