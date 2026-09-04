using System.Net.Http.Json;

namespace WardlineAI.Maui.Services.RiskAssessment;

// The two calls the questionnaire makes. Same arrangement as ProfileService:
// requests go through WardlineApiClient, so the session token is attached by the
// pipeline and nothing here touches it.
public sealed class RiskAssessmentService(WardlineApiClient api)
{
    public async Task<IReadOnlyList<Question>> GetQuestionsAsync(
        CancellationToken cancellationToken = default)
    {
        var response = await api.Http.GetFromJsonAsync<QuestionnaireResponse>(
            "/risk-assessment/questions", cancellationToken);

        // An empty questionnaire is not something to render as a page with no
        // questions on it — the caller turns this into the error state.
        return response?.Questions ?? [];
    }

    // Everything at once, at the end. Comes back with the assessment's id and,
    // when the AI service could score it in the same request, its score.
    public async Task<SubmittedAssessmentResponse> SubmitAsync(
        SubmitAssessmentRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PostAsJsonAsync(
            "/risk-assessment/submit", request, cancellationToken);

        response.EnsureSuccessStatusCode();

        return await ReadAsync(response, cancellationToken);
    }

    // Asks the API to score an assessment that came back pending — the retry
    // behind the page's "result not ready" state.
    //
    // Deliberately not a re-submit: posting the questionnaire again would store
    // a second assessment measuring the same ten minutes.
    public async Task<SubmittedAssessmentResponse> ScoreAsync(
        string assessmentId, CancellationToken cancellationToken = default)
    {
        using var response = await api.Http.PostAsync(
            $"/risk-assessment/{assessmentId}/score", content: null, cancellationToken);

        response.EnsureSuccessStatusCode();

        return await ReadAsync(response, cancellationToken);
    }

    private static async Task<SubmittedAssessmentResponse> ReadAsync(
        HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadFromJsonAsync<SubmittedAssessmentResponse>(cancellationToken);

        return body?.AssessmentId is { Length: > 0 }
            ? body
            : throw new InvalidOperationException("The API did not return an assessment id.");
    }
}
