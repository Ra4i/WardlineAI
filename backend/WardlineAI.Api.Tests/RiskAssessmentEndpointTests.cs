using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace WardlineAI.Api.Tests;

// The questionnaire end to end: what GET serves, what POST accepts, and what
// ends up in the stored row. The score ScoringService computes from those
// answers is RiskAssessmentScoringTests.cs's concern; this file is about the
// submission itself.
[Collection(nameof(PostgresCollection))]
public class RiskAssessmentEndpointTests(PostgresFixture fixture)
{
    private WardlineApiFactory CreateFactory() => new(connectionString: fixture.ConnectionString);

    // ---- The question bank --------------------------------------------------

    [Fact]
    public async Task Questions_cover_all_six_dimensions()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var questions = await GetQuestionsAsync(client);

        Assert.Equal(
            RiskDimensions.All.Order(),
            questions.Select(question => question.Dimension).Distinct().Order());
    }

    [Fact]
    public async Task Every_question_is_answerable()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        Assert.All(await GetQuestionsAsync(client), question =>
        {
            Assert.False(string.IsNullOrWhiteSpace(question.Prompt));
            Assert.True(Guid.TryParse(question.Id, out _));
            Assert.Contains(question.Kind, QuestionKinds.All);

            // A question with no options is a dead end, and one with duplicate
            // values cannot be scored unambiguously.
            Assert.NotEmpty(question.Options);
            Assert.Equal(
                question.Options.Count,
                question.Options.Select(option => option.Value).Distinct().Count());
            Assert.All(question.Options, option => Assert.False(string.IsNullOrWhiteSpace(option.Label)));
        });
    }

    // The bank is data, and the client renders whatever it is handed. This is
    // the test that says so: a question added by SQL alone shows up in the
    // questionnaire with no code change anywhere.
    [Fact]
    public async Task A_question_added_to_the_database_is_served_without_a_redeploy()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var before = await GetQuestionsAsync(client);

        await using (var context = fixture.CreateContext())
        {
            context.RiskAssessmentQuestions.Add(new RiskAssessmentQuestion
            {
                Dimension = RiskDimension.MentalState,
                Prompt = "Добавен по време на тест",
                Kind = QuestionKinds.Scale,
                Options = [new QuestionOption(0, "Да"), new QuestionOption(1, "Не")],

                // Last, so it does not disturb the seeded order.
                DisplayOrder = 10_000,
            });

            await context.SaveChangesAsync();
        }

        try
        {
            var after = await GetQuestionsAsync(client);

            Assert.Equal(before.Count + 1, after.Count);
            Assert.Contains(after, question => question.Prompt == "Добавен по време на тест");
        }
        finally
        {
            await RemoveAddedQuestionsAsync();
        }
    }

    [Fact]
    public async Task An_inactive_question_is_neither_served_nor_required()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        Guid retired;

        await using (var context = fixture.CreateContext())
        {
            var question = new RiskAssessmentQuestion
            {
                Dimension = RiskDimension.MentalState,
                Prompt = "Оттеглен въпрос",
                Kind = QuestionKinds.Scale,
                Options = [new QuestionOption(0, "Да")],
                DisplayOrder = 10_001,
                IsActive = false,
            };

            context.RiskAssessmentQuestions.Add(question);
            await context.SaveChangesAsync();
            retired = question.Id;
        }

        try
        {
            var questions = await GetQuestionsAsync(client);
            Assert.DoesNotContain(questions, question => question.Id == retired.ToString());

            // And a submission that omits it still succeeds.
            var response = await SubmitAsync(client, AnswerEverything(questions));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }
        finally
        {
            await RemoveAddedQuestionsAsync();
        }
    }

    // ---- A successful submission -------------------------------------------

    [Fact]
    public async Task A_complete_submission_is_created_and_returns_its_id()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await SubmitAsync(client, AnswerEverything(await GetQuestionsAsync(client)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<RiskAssessmentSubmittedResponse>();
        Assert.NotNull(created);
        Assert.True(Guid.TryParse(created.AssessmentId, out _));
    }

    // The task's own completion check: one row, with all six dimensions present
    // in the stored answers.
    [Fact]
    public async Task A_full_run_produces_one_row_carrying_all_six_dimensions()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var userId = await CurrentUserIdAsync(client);
        var questions = await GetQuestionsAsync(client);

        var response = await SubmitAsync(client, AnswerEverything(questions));
        response.EnsureSuccessStatusCode();

        await using var context = fixture.CreateContext();
        var assessment = await context.RiskAssessments.SingleAsync(row => row.UserId == userId);

        var stored = AssessmentAnswers.FromJson(assessment.Answers);

        Assert.Equal(questions.Count, stored.Answers.Count);
        Assert.Equal(
            RiskDimensions.All.Order(),
            stored.Answers.Select(answer => answer.Dimension).Distinct().Order());
    }

    [Fact]
    public async Task Every_stored_answer_carries_the_dimension_it_measures()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var userId = await CurrentUserIdAsync(client);
        var questions = await GetQuestionsAsync(client);

        // Deliberately not the first option everywhere, so a bug that stores a
        // fixed value rather than the submitted one shows up.
        var chosen = questions.ToDictionary(
            question => question.Id,
            question => question.Options[^1].Value);

        var response = await SubmitAsync(
            client,
            [.. chosen.Select(pair => new { questionId = pair.Key, value = pair.Value })]);

        response.EnsureSuccessStatusCode();

        await using var context = fixture.CreateContext();
        var assessment = await context.RiskAssessments.SingleAsync(row => row.UserId == userId);
        var stored = AssessmentAnswers.FromJson(assessment.Answers);

        Assert.Equal(AssessmentAnswers.CurrentSchemaVersion, stored.SchemaVersion);

        Assert.All(stored.Answers, answer =>
        {
            var question = questions.Single(q => q.Id == answer.QuestionId);

            // The dimension is the API's, taken from the bank — not something
            // the client got to assert about its own answer.
            Assert.Equal(question.Dimension, answer.Dimension);
            Assert.Contains(answer.Dimension, RiskDimensions.All);

            Assert.Equal(chosen[answer.QuestionId], answer.Value);

            // The label is frozen at submission time, so a later rewording of
            // the bank does not change what this row says was picked.
            Assert.Equal(
                question.Options.Single(option => option.Value == answer.Value).Label,
                answer.Label);
        });
    }

    // Scoring is this backend's own ScoringService, called synchronously from
    // Submit — see RiskAssessmentScoringTests.cs for the scored flow in full,
    // and ScoringServiceTests.cs for the method itself. What matters here is
    // just that a row never sits unscored.
    [Fact]
    public async Task A_submission_is_stored_already_scored()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var userId = await CurrentUserIdAsync(client);
        var response = await SubmitAsync(client, AnswerEverything(await GetQuestionsAsync(client)));
        response.EnsureSuccessStatusCode();

        await using var context = fixture.CreateContext();
        var assessment = await context.RiskAssessments.SingleAsync(row => row.UserId == userId);

        Assert.True(RiskLevels.IsScoredLevel(assessment.RiskLevel));
        Assert.NotNull(assessment.Score);
    }

    [Fact]
    public async Task Two_runs_are_two_rows()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var userId = await CurrentUserIdAsync(client);
        var questions = await GetQuestionsAsync(client);

        (await SubmitAsync(client, AnswerEverything(questions))).EnsureSuccessStatusCode();
        (await SubmitAsync(client, AnswerEverything(questions))).EnsureSuccessStatusCode();

        await using var context = fixture.CreateContext();

        // Assessments accumulate rather than overwrite: a questionnaire retaken
        // next month is new evidence, not a correction of the old one.
        Assert.Equal(2, await context.RiskAssessments.CountAsync(row => row.UserId == userId));
    }

    // ---- Rejected submissions ----------------------------------------------

    [Fact]
    public async Task An_incomplete_submission_is_rejected_and_stores_nothing()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var userId = await CurrentUserIdAsync(client);
        var questions = await GetQuestionsAsync(client);

        // Everything but the last question.
        var answers = AnswerEverything(questions).SkipLast(1).ToArray();

        var response = await SubmitAsync(client, answers);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorShapeAsync(response);

        await using var context = fixture.CreateContext();
        Assert.False(await context.RiskAssessments.AnyAsync(row => row.UserId == userId));
    }

    [Fact]
    public async Task An_empty_submission_is_rejected()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        Assert.Equal(HttpStatusCode.BadRequest, (await SubmitAsync(client, [])).StatusCode);
    }

    [Fact]
    public async Task A_submission_with_no_answers_property_is_rejected()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await client.PostAsJsonAsync("/risk-assessment/submit", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_answer_to_an_unknown_question_is_rejected()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var answers = AnswerEverything(await GetQuestionsAsync(client)).ToList();
        answers.Add(new { questionId = Guid.NewGuid().ToString(), value = 0 });

        Assert.Equal(HttpStatusCode.BadRequest, (await SubmitAsync(client, [.. answers])).StatusCode);
    }

    [Fact]
    public async Task An_answer_outside_the_offered_options_is_rejected()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var questions = await GetQuestionsAsync(client);

        var answers = questions
            .Select(question => new
            {
                questionId = question.Id,

                // One question answered with a value it never offered.
                value = question.Id == questions[0].Id ? 999 : question.Options[0].Value,
            })
            .ToArray();

        Assert.Equal(HttpStatusCode.BadRequest, (await SubmitAsync(client, [.. answers])).StatusCode);
    }

    [Fact]
    public async Task A_question_answered_twice_is_rejected()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var questions = await GetQuestionsAsync(client);
        var answers = AnswerEverything(questions).ToList();
        answers.Add(new { questionId = questions[0].Id, value = questions[0].Options[0].Value });

        Assert.Equal(HttpStatusCode.BadRequest, (await SubmitAsync(client, [.. answers])).StatusCode);
    }

    [Fact]
    public async Task A_malformed_question_id_is_rejected()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var response = await SubmitAsync(client, [new { questionId = "not-a-guid", value = 0 }]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // The dimension is never taken from the client, so there is no key for one
    // in the request contract — and an attempt to send it is refused rather
    // than quietly ignored.
    [Fact]
    public async Task A_client_cannot_label_its_own_answer_with_a_dimension()
    {
        using var factory = CreateFactory();
        var client = await CreateSignedInClientAsync(factory);

        var questions = await GetQuestionsAsync(client);

        var response = await SubmitAsync(
            client,
            [.. questions.Select(question => new
            {
                questionId = question.Id,
                value = question.Options[0].Value,
                dimension = RiskDimensions.DepressiveSymptoms,
            })]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- Access -------------------------------------------------------------

    [Fact]
    public async Task The_questionnaire_requires_a_session()
    {
        using var factory = CreateFactory();
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/risk-assessment/questions")).StatusCode);

        var submit = await client.PostAsJsonAsync("/risk-assessment/submit", new { answers = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.Unauthorized, submit.StatusCode);
    }

    [Fact]
    public async Task An_assessment_belongs_to_the_session_that_submitted_it()
    {
        using var factory = CreateFactory();

        var first = await CreateSignedInClientAsync(factory);
        var second = await CreateSignedInClientAsync(factory);

        var firstUser = await CurrentUserIdAsync(first);
        var secondUser = await CurrentUserIdAsync(second);

        var questions = await GetQuestionsAsync(first);
        (await SubmitAsync(first, AnswerEverything(questions))).EnsureSuccessStatusCode();

        await using var context = fixture.CreateContext();

        Assert.Equal(1, await context.RiskAssessments.CountAsync(row => row.UserId == firstUser));
        Assert.Equal(0, await context.RiskAssessments.CountAsync(row => row.UserId == secondUser));
    }

    // ---- Helpers ------------------------------------------------------------

    private static object[] AnswerEverything(IReadOnlyList<QuestionResponse> questions) =>
        [.. questions.Select(question => new { questionId = question.Id, value = question.Options[0].Value })];

    private static async Task<IReadOnlyList<QuestionResponse>> GetQuestionsAsync(HttpClient client)
    {
        var response = await client.GetFromJsonAsync<RiskAssessmentQuestionsResponse>("/risk-assessment/questions");

        Assert.NotNull(response);
        Assert.NotEmpty(response.Questions);

        return response.Questions;
    }

    private static Task<HttpResponseMessage> SubmitAsync(HttpClient client, object[] answers) =>
        client.PostAsJsonAsync("/risk-assessment/submit", new { answers });

    private static async Task<Guid> CurrentUserIdAsync(HttpClient client)
    {
        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");

        return Guid.Parse(profile!.UserId);
    }

    // Leaves the seeded bank as it found it, so the tests that assert on the
    // whole questionnaire are not at the mercy of ordering.
    private async Task RemoveAddedQuestionsAsync()
    {
        await using var context = fixture.CreateContext();

        await context.RiskAssessmentQuestions
            .Where(question => question.DisplayOrder >= 10_000)
            .ExecuteDeleteAsync();
    }

    private static async Task AssertErrorShapeAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        var error = document.RootElement.GetProperty("error");
        Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("code").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("message").GetString()));
    }

    private static async Task<HttpClient> CreateSignedInClientAsync(WardlineApiFactory factory)
    {
        var created = await factory.CreateClient().PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        return client;
    }
}
