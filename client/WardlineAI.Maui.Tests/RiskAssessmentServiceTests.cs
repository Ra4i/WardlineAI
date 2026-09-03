using System.Text.Json;
using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Tests;

// The two calls the questionnaire makes, over the fake API. The point of most of
// these is the data-driven claim: the client renders whatever the server sends
// and holds no copy of the questionnaire.
public class RiskAssessmentServiceTests
{
    [Fact]
    public async Task The_questionnaire_arrives_from_the_server()
    {
        var services = await SignedInAsync();

        var questions = await services.Assessments.GetQuestionsAsync();

        Assert.Equal(3, questions.Count);
        Assert.Equal("substance_use_frequency", questions[0].Dimension);
        Assert.Equal(3, questions[0].Options.Count);
    }

    // TASK-010's actual requirement: the question set is editable without
    // redeploying the client. Rewriting the bank server-side changes what the
    // app asks, with no client change at all.
    [Fact]
    public async Task A_reworded_bank_changes_the_app_without_a_new_build()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        harness.Api.Questions =
        [
            new Question("brand-new", "social_contacts", "Съвсем нов въпрос?", "choice",
                [new QuestionOption(4, "Да"), new QuestionOption(5, "Не")]),
        ];

        var questions = await services.Assessments.GetQuestionsAsync();
        var question = Assert.Single(questions);

        Assert.Equal("Съвсем нов въпрос?", question.Prompt);
        Assert.Equal([4, 5], question.Options.Select(option => option.Value));

        // And it is answerable end to end, not merely renderable.
        var flow = new QuestionnaireFlow(questions);
        flow.Select(5);

        Assert.NotEmpty((await services.Assessments.SubmitAsync(flow.BuildSubmission())).AssessmentId);
    }

    [Fact]
    public async Task A_full_run_is_submitted_at_once_and_returns_an_id()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var flow = new QuestionnaireFlow(await services.Assessments.GetQuestionsAsync());
        flow.Select(1);
        flow.Forward();
        flow.Select(1);
        flow.Forward();
        flow.Select(0);

        var submitted = await services.Assessments.SubmitAsync(flow.BuildSubmission());

        Assert.True(Guid.TryParse(submitted.AssessmentId, out _));

        // One request carrying the whole questionnaire, not one per question.
        var body = JsonSerializer.Deserialize<JsonElement>(Assert.Single(harness.Api.ObservedSubmissions));
        var answers = body.GetProperty("answers").EnumerateArray().ToList();

        Assert.Equal(3, answers.Count);
        Assert.Equal(["questionId", "value"], answers[0].EnumerateObject().Select(property => property.Name));
    }

    [Fact]
    public async Task A_refused_submission_surfaces_rather_than_looking_saved()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        var flow = new QuestionnaireFlow(await services.Assessments.GetQuestionsAsync());
        flow.Select(0);
        flow.Forward();
        flow.Select(0);
        flow.Forward();
        flow.Select(0);

        harness.Api.FailNextSubmission = true;

        await Assert.ThrowsAsync<HttpRequestException>(
            () => services.Assessments.SubmitAsync(flow.BuildSubmission()));

        // The answers survive the failure, so the retry button costs the user
        // nothing.
        Assert.True(flow.IsComplete);
        Assert.NotEmpty((await services.Assessments.SubmitAsync(flow.BuildSubmission())).AssessmentId);
    }

    // An empty bank is not an empty questionnaire — the page turns this into the
    // error state rather than a screen with no questions on it.
    [Fact]
    public async Task An_empty_bank_comes_back_as_no_questions()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        harness.Api.Questions = [];

        Assert.Empty(await services.Assessments.GetQuestionsAsync());
    }

    // The questionnaire is behind the session like every other feature call: the
    // handler attaches the token, and the service never touches it.
    [Fact]
    public async Task The_questionnaire_is_requested_with_the_session_token()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        await services.Assessments.GetQuestionsAsync();

        Assert.NotNull(harness.Api.ObservedAuthorizationHeaders[^1]);
    }

    // ---- The pending-score state -------------------------------------------

    [Fact]
    public async Task A_submission_carries_its_score_back_when_the_ai_service_was_reachable()
    {
        var services = await SignedInAsync();
        var flow = await CompletedFlowAsync(services);

        var submitted = await services.Assessments.SubmitAsync(flow.BuildSubmission());

        Assert.True(submitted.Scored);
        Assert.Equal(42, submitted.Score);
        Assert.Equal(RiskLevels.Moderate, submitted.Level);
    }

    // The answers are stored either way — a scoring service that is down must
    // not cost the user the questionnaire.
    [Fact]
    public async Task An_unscored_submission_still_returns_a_stored_assessment()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        harness.Api.NextSubmissionComesBackUnscored = true;

        var flow = await CompletedFlowAsync(services);
        var submitted = await services.Assessments.SubmitAsync(flow.BuildSubmission());

        Assert.NotEmpty(submitted.AssessmentId);

        // No score and no level, rather than a zero the page could render as a
        // measured result.
        Assert.False(submitted.Scored);
        Assert.Null(submitted.Score);
        Assert.Null(submitted.Level);
    }

    [Fact]
    public async Task A_pending_score_can_be_retried_without_resubmitting()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        harness.Api.NextSubmissionComesBackUnscored = true;

        var flow = await CompletedFlowAsync(services);
        var submitted = await services.Assessments.SubmitAsync(flow.BuildSubmission());

        var scored = await services.Assessments.ScoreAsync(submitted.AssessmentId);

        Assert.True(scored.Scored);
        Assert.Equal(RiskLevels.High, scored.Level);
        Assert.Equal(submitted.AssessmentId, scored.AssessmentId);

        // One submission, not two: the retry scored the assessment that already
        // existed rather than posting the questionnaire again.
        Assert.Single(harness.Api.ObservedSubmissions);
        Assert.Equal(1, harness.Api.ScoreRetries);
    }

    [Fact]
    public async Task A_failed_retry_surfaces_so_the_page_can_stay_on_its_retry_state()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();
        await services.Router.ResolveStartRouteAsync();

        harness.Api.NextSubmissionComesBackUnscored = true;

        var flow = await CompletedFlowAsync(services);
        var submitted = await services.Assessments.SubmitAsync(flow.BuildSubmission());

        harness.Api.FailNextScore = true;

        await Assert.ThrowsAsync<HttpRequestException>(
            () => services.Assessments.ScoreAsync(submitted.AssessmentId));

        // And trying once more still works: nothing was lost by the failure.
        Assert.True((await services.Assessments.ScoreAsync(submitted.AssessmentId)).Scored);
    }

    [Theory]
    [InlineData(RiskLevels.Low, "Нисък риск")]
    [InlineData(RiskLevels.Moderate, "Умерен риск")]
    [InlineData(RiskLevels.High, "Висок риск")]
    public void Every_level_the_service_can_return_has_a_label(string level, string expected)
    {
        Assert.Equal(expected, RiskLevels.LabelFor(level));
    }

    // A level this build has never heard of is shown as "not ready" rather than
    // printed raw — the page checks LabelFor for exactly this.
    [Theory]
    [InlineData("catastrophic")]
    [InlineData("pending")]
    [InlineData(null)]
    public void An_unrecognised_level_has_no_label(string? level)
    {
        Assert.Null(RiskLevels.LabelFor(level));
    }

    private static async Task<QuestionnaireFlow> CompletedFlowAsync(ClientHarness.Services services)
    {
        var flow = new QuestionnaireFlow(await services.Assessments.GetQuestionsAsync());

        while (true)
        {
            flow.Select(flow.Current.Options[0].Value);

            if (flow.IsOnLastQuestion)
            {
                return flow;
            }

            flow.Forward();
        }
    }

    private static async Task<ClientHarness.Services> SignedInAsync()
    {
        var services = ClientHarness.Create().Launch();
        await services.Router.ResolveStartRouteAsync();

        return services;
    }
}
